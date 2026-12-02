using JobRadar.Business.Collectors;
using JobRadar.Business.Dedup;
using JobRadar.Business.Filtering;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Services;

public class JobIngestService(
    JobRadarDbContext db, IOptions<FilterOptions> filter, ILogger<JobIngestService> log)
{
    /// <summary>Runs the collector if it is due and its monthly quota allows. Returns true if it ran.</summary>
    public async Task<bool> RunIfDueAsync(IJobCollector collector, CancellationToken ct, DateTime? now = null)
    {
        var utcNow = now ?? DateTime.UtcNow;
        var source = collector.Source;

        var last = await db.CollectorRuns.Where(r => r.Source == source)
            .MaxAsync(r => (DateTime?)r.RanAt, ct);
        if (last is not null && utcNow - last < collector.MinInterval)
        {
            log.LogDebug("{Source} last ran at {Last:u}, skipping", source, last);
            return false;
        }

        // Rows without a CanonicalKey (before the first `reprocess`) would be duplicated by new ingests.
        if (await db.JobPostings.AnyAsync(j => j.CanonicalKey == null, ct))
        {
            log.LogWarning("{Source} skipped: JobPostings without CanonicalKey exist. Run: dotnet run --project src/JobRadar.Worker -- reprocess", source);
            return false;
        }

        if (collector.MonthlyRequestLimit is { } limit)
        {
            var monthStart = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var used = await db.CollectorRuns.Where(r => r.Source == source && r.RanAt >= monthStart)
                .SumAsync(r => r.RequestCount, ct);
            if (used > limit)
            {
                log.LogWarning("{Source} monthly request total {Used} exceeds {Limit}; not calling the API",
                    source, used, limit);
                return false;
            }
        }

        var run = new CollectorRun { Source = source, RanAt = utcNow };
        var updated = 0;
        try
        {
            var result = await collector.CollectAsync(ct);
            run.RequestCount = result.RequestCount;
            run.Fetched = result.Jobs.Count;
            run.Error = result.Error;

            (run.Inserted, updated) = await UpsertAsync(result.Jobs, source, utcNow, ct);

            // Saved in the same SaveChanges as the jobs: a failed save leaves the mails unprocessed.
            db.ProcessedEmails.AddRange((result.ProcessedMessages ?? []).Select(m => new ProcessedEmail
            {
                MessageId = m.Id, Source = source, ProcessedAt = utcNow, JobsFound = m.JobsFound
            }));
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "{Source} run failed", source);
            run.Error = e.Message;
        }

        // Always record the run (even on failure) so a failing run is not retried before MinInterval.
        db.CollectorRuns.Add(run);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e)
        {
            // Drop the failed batch but still record the run, otherwise the API would be re-called every tick.
            log.LogError(e, "{Source} saving jobs failed", source);
            db.ChangeTracker.Clear();
            run.Inserted = 0;
            run.Error = "SAVE_FAILED: " + e.GetBaseException().Message;
            db.CollectorRuns.Add(run);
            await db.SaveChangesAsync(ct);
        }
        log.LogInformation("{Source} run done: {Requests} requests, {Fetched} fetched, {Inserted} inserted, {Updated} enriched",
            source, run.RequestCount, run.Fetched, run.Inserted, updated);
        return true;
    }

    /// <summary>New postings are inserted; ones whose CanonicalKey exists are enriched (also within the batch).</summary>
    private async Task<(int Inserted, int Updated)> UpsertAsync(
        List<JobPosting> jobs, string source, DateTime now, CancellationToken ct)
    {
        foreach (var j in jobs) j.CanonicalKey = CanonicalKey.For(j.Source, j.ExternalId, j.ExternalUrl);

        var keys = jobs.Select(j => j.CanonicalKey!).Distinct().ToList();
        var byKey = (await db.JobPostings.Where(j => keys.Contains(j.CanonicalKey!)).ToListAsync(ct))
            .ToDictionary(j => j.CanonicalKey!);

        var inserted = 0;
        var updated = new HashSet<string>();
        foreach (var job in jobs)
        {
            if (byKey.TryGetValue(job.CanonicalKey!, out var existing))
            {
                JobMerger.Enrich(existing, job, source, now);
                JobFilter.Apply(existing, filter.Value); // a new description can change the outcome
                if (existing.Id != 0) updated.Add(existing.CanonicalKey!);
                continue;
            }

            job.SeenInSources = source;
            job.FirstSeenAt = job.LastSeenAt = now;
            JobFilter.Apply(job, filter.Value);
            db.JobPostings.Add(job);
            byKey[job.CanonicalKey!] = job;
            inserted++;
        }
        return (inserted, updated.Count);
    }
}
