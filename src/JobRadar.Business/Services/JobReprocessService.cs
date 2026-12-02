using JobRadar.Business.Dedup;
using JobRadar.Business.Filtering;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Services;

public record ReprocessSummary(
    int Total, int Deleted, int Passed, int Rejected, int Internships, IReadOnlyList<string> Merges);

/// <summary>
/// Backfills CanonicalKey, merges duplicates (keeping the row that has a description) and re-applies the filter
/// to every row. Safe to re-run whenever the Filter rules change.
/// </summary>
public class JobReprocessService(JobRadarDbContext db, IOptions<FilterOptions> filter)
{
    public async Task<ReprocessSummary> RunAsync(bool dryRun, CancellationToken ct)
    {
        var rows = await db.JobPostings.ToListAsync(ct);
        var groups = rows
            .GroupBy(r => CanonicalKey.For(r.Source, r.ExternalId, r.ExternalUrl))
            .ToList();

        var survivors = new List<(JobPosting Row, string Key)>();
        var losers = new List<JobPosting>();
        var merges = new List<string>();

        foreach (var g in groups)
        {
            var ordered = g.OrderByDescending(r => !string.IsNullOrWhiteSpace(r.Description)).ThenBy(r => r.Id).ToList();
            var survivor = ordered[0];
            foreach (var loser in ordered.Skip(1))
            {
                JobMerger.MergeDuplicate(survivor, loser);
                losers.Add(loser);
                merges.Add($"{g.Key}: kept #{survivor.Id} ({survivor.Source}), merged #{loser.Id} ({loser.Source})");
            }
            survivors.Add((survivor, g.Key));
        }

        foreach (var (row, _) in survivors)
        {
            if (string.IsNullOrWhiteSpace(row.SeenInSources)) row.SeenInSources = row.Source;
            if (row.FirstSeenAt == default) row.FirstSeenAt = row.CollectedAt;
            if (row.LastSeenAt == default) row.LastSeenAt = row.CollectedAt;
            JobFilter.Apply(row, filter.Value);
        }

        var summary = new ReprocessSummary(
            survivors.Count, losers.Count,
            survivors.Count(s => s.Row.FilterStatus == FilterStatus.Passed),
            survivors.Count(s => s.Row.FilterStatus == FilterStatus.Rejected),
            survivors.Count(s => s.Row.IsInternship), merges);

        if (dryRun)
        {
            db.ChangeTracker.Clear(); // nothing is written
            return summary;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // 1) Delete the duplicates (survivors already carry their data). No key has been written yet,
        // and NULL keys are outside the filtered unique index, so nothing can collide.
        db.JobPostings.RemoveRange(losers);
        await db.SaveChangesAsync(ct);

        // 2) Only now assign keys: each key is held by exactly one row.
        foreach (var (row, key) in survivors) row.CanonicalKey = key;
        await db.SaveChangesAsync(ct);

        await tx.CommitAsync(ct);
        return summary;
    }
}
