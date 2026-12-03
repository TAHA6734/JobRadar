using JobRadar.Business.Classification;
using JobRadar.Business.Llm;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Eval;

/// <summary>Classifies labeled-but-unclassified jobs (budget permitting, results cached), then builds and writes the report.</summary>
public class EvalService(JobRadarDbContext db, ClassificationService classification, IOptions<LlmOptions> options)
{
    public async Task<(EvalResult Result, string Path)> RunAsync(string outputDir, CancellationToken ct)
    {
        var o = options.Value;
        var pv = new PromptBuilder(o).PromptVersion;
        var started = DateTime.UtcNow;

        var labeled = await db.JobPostings
            .Where(j => j.HumanIsNewGradFriendly != null && j.HumanCategory != null)
            .OrderBy(j => j.Id).ToListAsync(ct);

        var existing = (await db.JobClassifications.Where(c => c.Model == o.Model && c.PromptVersion == pv).ToListAsync(ct))
            .ToDictionary(c => c.JobId);

        var budgetStopped = false;
        foreach (var job in labeled.Where(j => !existing.ContainsKey(j.Id)))
        {
            // MaxJobsPerRun does not apply to eval; the monthly budget always does.
            var (result, stopped) = await classification.ClassifyOneAsync(job, ct);
            if (stopped) { budgetStopped = true; break; }
            if (result is not null) existing[job.Id] = result;
        }

        var calls = await db.LlmCalls.Where(c => c.CreatedAt >= started && c.Model == o.Model).ToListAsync(ct);
        var rows = labeled.Select(j => new EvalRow(j.Id, j.Title, j.Company, j.HumanIsNewGradFriendly!.Value, j.HumanCategory!,
            j.FilterStatus, existing.GetValueOrDefault(j.Id))).ToList();

        var run = new EvalRunInfo(DateTime.UtcNow, o.Model, pv, calls.Count, calls.Sum(c => c.InputTokens), calls.Sum(c => c.OutputTokens),
            calls.Sum(c => c.EstimatedCostUsd), budgetStopped);
        var result2 = EvalReport.Compute(rows, run);

        Directory.CreateDirectory(outputDir);
        var path = Path.Combine(outputDir, $"eval-{run.Date:yyyy-MM-dd}.md");
        await File.WriteAllTextAsync(path, EvalReport.ToMarkdown(result2), ct);
        return (result2, path);
    }
}
