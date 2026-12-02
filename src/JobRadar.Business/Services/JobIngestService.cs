using JobRadar.Business.Collectors;
using JobRadar.Business.Collectors.JSearch;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobRadar.Business.Services;

public class JobIngestService(JobRadarDbContext db, IJobCollector collector, ILogger<JobIngestService> log)
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromHours(24);

    /// <summary>Runs the collector if it is due and the monthly quota allows. Returns true if it ran.</summary>
    public async Task<bool> RunIfDueAsync(CancellationToken ct, DateTime? now = null)
    {
        var utcNow = now ?? DateTime.UtcNow;
        var source = collector.Source;

        var last = await db.CollectorRuns.Where(r => r.Source == source)
            .MaxAsync(r => (DateTime?)r.RanAt, ct);
        if (last is not null && utcNow - last < MinInterval)
        {
            log.LogDebug("{Source} last ran at {Last:u}, skipping", source, last);
            return false;
        }

        var monthStart = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var used = await db.CollectorRuns.Where(r => r.Source == source && r.RanAt >= monthStart)
            .SumAsync(r => r.RequestCount, ct);
        if (used > JSearchOptions.MonthlyRequestLimit)
        {
            log.LogWarning("{Source} monthly request total {Used} exceeds {Limit}; not calling the API",
                source, used, JSearchOptions.MonthlyRequestLimit);
            return false;
        }

        var run = new CollectorRun { Source = source, RanAt = utcNow };
        try
        {
            var result = await collector.CollectAsync(ct);
            run.RequestCount = result.RequestCount;
            run.Fetched = result.Jobs.Count;
            run.Error = result.Error;

            var ids = result.Jobs.Select(j => j.ExternalId).ToList();
            var existing = (await db.JobPostings.Where(j => j.Source == source && ids.Contains(j.ExternalId))
                .Select(j => j.ExternalId).ToListAsync(ct)).ToHashSet();
            var fresh = result.Jobs.Where(j => !existing.Contains(j.ExternalId)).ToList();

            db.JobPostings.AddRange(fresh);
            run.Inserted = fresh.Count;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "{Source} run failed", source);
            run.Error = e.Message;
        }

        // Always record the run (even on failure) so a failing run is not retried hourly and burns quota.
        db.CollectorRuns.Add(run);
        await db.SaveChangesAsync(ct);
        log.LogInformation("{Source} run done: {Requests} requests, {Fetched} fetched, {Inserted} inserted",
            source, run.RequestCount, run.Fetched, run.Inserted);
        return true;
    }
}
