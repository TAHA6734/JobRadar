using JobRadar.Entity;

namespace JobRadar.Business.Collectors;

/// <summary>A source message (e.g. an email) that was read, with how many jobs it yielded.</summary>
public record ProcessedMessage(string Id, int JobsFound);

public record CollectResult(
    List<JobPosting> Jobs,
    int RequestCount,
    string? Error = null,
    IReadOnlyList<ProcessedMessage>? ProcessedMessages = null);

public interface IJobCollector
{
    string Source { get; }

    /// <summary>Minimum time between two runs, measured from the last CollectorRun of this Source.</summary>
    TimeSpan MinInterval { get; }

    /// <summary>If set, no run starts once this month's RequestCount total for the Source exceeds it.</summary>
    int? MonthlyRequestLimit { get; }

    Task<CollectResult> CollectAsync(CancellationToken ct);
}
