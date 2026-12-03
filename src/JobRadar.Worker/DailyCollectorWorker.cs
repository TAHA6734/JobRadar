using JobRadar.Business.Classification;
using JobRadar.Business.Collectors;
using JobRadar.Business.Llm;
using JobRadar.Business.Services;

using Microsoft.Extensions.Options;

namespace JobRadar.Worker;

public class DailyCollectorWorker(IServiceScopeFactory scopes, IOptions<LlmOptions> llm, ILogger<DailyCollectorWorker> log) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var classify = !string.IsNullOrWhiteSpace(llm.Value.ApiKey);
        if (!classify) log.LogInformation("Llm:ApiKey is not set; automatic classification disabled (use user-secrets to enable).");
        using var timer = new PeriodicTimer(CheckInterval);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var ingest = scope.ServiceProvider.GetRequiredService<JobIngestService>();
                foreach (var collector in scope.ServiceProvider.GetServices<IJobCollector>())
                {
                    // One collector failing must not stop the others.
                    try { await ingest.RunIfDueAsync(collector, stoppingToken); }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        log.LogError(e, "{Source} tick failed", collector.Source);
                    }
                }

                // After ingest: classify new effectively-Passed jobs (budget and per-run caps apply inside).
                if (classify)
                {
                    try { await scope.ServiceProvider.GetRequiredService<ClassificationService>().RunPendingAsync(null, false, stoppingToken); }
                    catch (Exception e) when (e is not OperationCanceledException) { log.LogError(e, "Classification failed"); }
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Collector tick failed");
            }
        } while (await WaitAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
