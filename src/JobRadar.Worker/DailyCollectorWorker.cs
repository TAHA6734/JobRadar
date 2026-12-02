using JobRadar.Business.Collectors;
using JobRadar.Business.Services;

namespace JobRadar.Worker;

public class DailyCollectorWorker(IServiceScopeFactory scopes, ILogger<DailyCollectorWorker> log) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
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
