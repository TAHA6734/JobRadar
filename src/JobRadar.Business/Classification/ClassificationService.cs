using JobRadar.Business.Llm;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Classification;

public record ClassifyRunSummary(
    int Candidates, int Classified, int Failed, bool BudgetStopped, decimal SpentThisMonthUsd, IReadOnlyList<string> Dry);

public class ClassificationService(
    JobRadarDbContext db, JobClassifier classifier, IOptions<LlmOptions> options, ILogger<ClassificationService> log)
{
    /// <summary>Jobs with this many failed calls for the current Model+PromptVersion are not retried automatically.</summary>
    public const int MaxFailedCalls = 4;

    private LlmOptions O => options.Value;
    private string PromptVersion => new PromptBuilder(O).PromptVersion;

    public static async Task<decimal> MonthToDateSpendAsync(JobRadarDbContext db, DateTime utcNow, CancellationToken ct)
    {
        var start = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        // Summed client-side: SQLite (used in tests) cannot aggregate decimals, and a month holds few rows.
        var costs = await db.LlmCalls.Where(c => c.CreatedAt >= start).Select(c => c.EstimatedCostUsd).ToListAsync(ct);
        return costs.Sum();
    }

    /// <summary>Effectively Passed jobs without a classification for the current Model+PromptVersion, newest first.</summary>
    public async Task<List<JobPosting>> FindCandidatesAsync(int take, CancellationToken ct)
    {
        var model = O.Model;
        var pv = PromptVersion;
        return await db.JobPostings
            .Where(j => (j.FilterOverride ?? j.FilterStatus) == FilterStatus.Passed
                && !db.JobClassifications.Any(c => c.JobId == j.Id && c.Model == model && c.PromptVersion == pv)
                && db.LlmCalls.Count(c => c.JobId == j.Id && c.Model == model && c.PromptVersion == pv && !c.Success) < MaxFailedCalls)
            .OrderByDescending(j => j.FirstSeenAt).ThenByDescending(j => j.Id)
            .Take(take).ToListAsync(ct);
    }

    public async Task<ClassifyRunSummary> RunPendingAsync(int? limit, bool dryRun, CancellationToken ct)
    {
        var take = Math.Min(limit ?? O.MaxJobsPerRun, O.MaxJobsPerRun);
        var candidates = await FindCandidatesAsync(take, ct);
        var spent = await MonthToDateSpendAsync(db, DateTime.UtcNow, ct);

        if (dryRun)
            return new ClassifyRunSummary(candidates.Count, 0, 0, spent >= O.MonthlyBudgetUsd, spent,
                candidates.Select(j => $"#{j.Id} {j.Title} ({j.Company})").ToList());

        int ok = 0, failed = 0;
        var budgetStopped = false;
        foreach (var job in candidates)
        {
            var (result, stopped) = await ClassifyOneAsync(job, ct);
            if (stopped) { budgetStopped = true; break; }
            if (result is not null) ok++; else failed++;
        }
        spent = await MonthToDateSpendAsync(db, DateTime.UtcNow, ct);
        log.LogInformation("Classification run: {Candidates} candidates, {Ok} classified, {Failed} failed, month spend ${Spent:F4} of ${Budget}",
            candidates.Count, ok, failed, spent, O.MonthlyBudgetUsd);
        return new ClassifyRunSummary(candidates.Count, ok, failed, budgetStopped, spent, []);
    }

    /// <summary>Classifies one job (also used by eval). Writes LlmCalls for every attempt and the classification on success.
    /// Stopped = the monthly budget blocked the call.</summary>
    public async Task<(JobClassification? Result, bool Stopped)> ClassifyOneAsync(JobPosting job, CancellationToken ct)
    {
        var spent = await MonthToDateSpendAsync(db, DateTime.UtcNow, ct);
        if (spent >= O.MonthlyBudgetUsd)
        {
            log.LogWarning("LLM monthly budget reached (${Spent:F4} >= ${Budget}); not calling the API", spent, O.MonthlyBudgetUsd);
            return (null, true);
        }

        var running = spent;
        var outcome = await classifier.ClassifyAsync(job, () => running < O.MonthlyBudgetUsd, ct);
        var pv = PromptVersion;
        foreach (var a in outcome.Attempts)
        {
            running += a.CostUsd;
            db.LlmCalls.Add(new LlmCall
            {
                JobId = job.Id, Model = O.Model, PromptVersion = pv, InputTokens = a.InputTokens, OutputTokens = a.OutputTokens,
                EstimatedCostUsd = a.CostUsd, LatencyMs = a.LatencyMs, Success = a.Success, Error = Trim(a.Error), CreatedAt = DateTime.UtcNow,
            });
            log.LogInformation("LLM call job #{Job} model {Model}: {In} in / {Out} out tokens, ~${Cost:F6}, {Ms} ms, {Status}",
                job.Id, O.Model, a.InputTokens, a.OutputTokens, a.CostUsd, a.LatencyMs, a.Success ? "ok" : "failed: " + a.Error);
        }
        if (outcome.Result is not null) db.JobClassifications.Add(outcome.Result);
        await db.SaveChangesAsync(ct);
        return (outcome.Result, outcome.Result is null && outcome.Attempts.Count == 0);
    }

    private static string? Trim(string? s) => s is { Length: > 1000 } ? s[..1000] : s;
}
