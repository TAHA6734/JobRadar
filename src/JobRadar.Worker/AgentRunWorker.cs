using JobRadar.Business.Agent;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobRadar.Worker;

/// <summary>Fast loop (Agent:PollSeconds) that processes Pending AgentRuns created by the API. Only the Worker holds the LLM key.</summary>
public class AgentRunWorker(IServiceScopeFactory scopes, IOptions<AgentOptions> options, ILogger<AgentRunWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.PollSeconds)));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<JobRadarDbContext>();
                var stale = await AgentRunner.FailStaleAsync(db, options.Value.MaxRunSeconds, stoppingToken);
                if (stale > 0) log.LogWarning("{Count} stale agent run(s) marked Failed", stale);

                var ids = await db.AgentRuns.Where(r => r.Status == AgentRunStatus.Pending).OrderBy(r => r.CreatedAt).Select(r => r.Id).ToListAsync(stoppingToken);
                foreach (var id in ids)
                {
                    if (!await AgentRunner.TryClaimAsync(db, id, stoppingToken)) continue;
                    using var runScope = scopes.CreateScope(); // fresh DbContext + per-run runner state
                    var run = await runScope.ServiceProvider.GetRequiredService<AgentRunner>().RunAsync(id, stoppingToken);
                    log.LogInformation("Agent run {Id} {Status}: steps={Steps} cost=${Cost:F4}", run.Id, run.Status, run.StepCount, run.EstimatedCostUsd);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Agent tick failed");
            }
        } while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
