using JobRadar.Entity;

namespace JobRadar.API;

public record JobListItem(
    int Id, string Title, string? Company, string Location, string Source, string SeenInSources, string ExternalUrl,
    JobStatus Status, FilterStatus FilterStatus, string? FilterReason, FilterStatus? FilterOverride, FilterStatus EffectiveFilterStatus,
    bool IsInternship, DateTime FirstSeenAt, DateTime? PostedAt,
    bool? HumanIsNewGradFriendly, string? HumanCategory, bool? HumanIsSoftwareRole, bool IsLabeled,
    int? FitScore, string? LlmCategory, bool? InputHadDescription);

public record ClassificationDto(
    bool IsNewGradFriendly, string Category, int FitScore, string Summary, string Reasoning, string[] TechStack,
    string Model, string PromptVersion, bool InputHadDescription, DateTime CreatedAt, bool? IsSoftwareRole, string? Confidence);

public record JobDetail(
    JobListItem Item, string? Description, string? FilterOverrideNote, DateTime? LabeledAt, ClassificationDto? Classification);

public record PagedResult<T>(List<T> Items, int Total, int Page, int PageSize);

public record StatusRequest(string? Status);
public record FilterOverrideRequest(string? Override, string? Note);
/// <summary>All three set = fully labeled; all null = clear the label.</summary>
public record LabelRequest(bool? IsNewGradFriendly, string? Category, bool? IsSoftwareRole);

public record RunInfo(string Source, DateTime RanAt, int RequestCount, int Fetched, int Inserted, string? Error);
public record StatsResponse(
    int Total, int Labeled,
    Dictionary<string, int> BySource, Dictionary<string, int> ByFilterStatus, Dictionary<string, int> ByStatus,
    List<RunInfo> LastRuns, int JSearchUsedThisMonth, int JSearchLimit, bool GmailReauthRequired,
    decimal LlmSpentThisMonthUsd, decimal LlmBudgetUsd, decimal AgentSpentThisMonthUsd, decimal AgentBudgetUsd);
