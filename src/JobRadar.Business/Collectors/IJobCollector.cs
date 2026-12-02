using JobRadar.Entity;

namespace JobRadar.Business.Collectors;

public record CollectResult(List<JobPosting> Jobs, int RequestCount, string? Error = null);

public interface IJobCollector
{
    string Source { get; }
    Task<CollectResult> CollectAsync(CancellationToken ct);
}
