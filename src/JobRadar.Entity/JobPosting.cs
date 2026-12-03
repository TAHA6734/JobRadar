namespace JobRadar.Entity;

public class JobPosting
{
    public int Id { get; set; }
    public required string Source { get; set; }
    public required string ExternalId { get; set; }
    public required string ExternalUrl { get; set; }
    public required string Title { get; set; }
    public string? Company { get; set; }
    public required string Location { get; set; }
    public string? Description { get; set; }
    public DateTime? PostedAt { get; set; }
    public DateTime CollectedAt { get; set; }

    // Filled by the LLM classifier (phase 4).
    public bool? IsNewGradFriendly { get; set; }
    public string? Category { get; set; }
    public int? FitScore { get; set; }
    public string? Summary { get; set; }
    public string? Reasoning { get; set; }

    public JobStatus Status { get; set; } = JobStatus.Yeni;

    /// <summary>"li:{linkedinId}" or "js:{externalId}". Null only before the first `reprocess` after the phase 3 migration.</summary>
    public string? CanonicalKey { get; set; }
    /// <summary>Comma separated, e.g. "JSearch,LinkedInEmail".</summary>
    public string SeenInSources { get; set; } = "";
    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }

    // Rule filter result (phase 3). Rows are marked, never deleted.
    public FilterStatus FilterStatus { get; set; } = FilterStatus.Pending;
    public string? FilterReason { get; set; }
    public bool IsInternship { get; set; }

    // Manual decisions (phase 5). reprocess / ingest NEVER write these. Effective filter = FilterOverride ?? FilterStatus.
    public FilterStatus? FilterOverride { get; set; }
    public string? FilterOverrideNote { get; set; }

    // Human label for the phase 4 eval set. "Fully labeled" = both fields set.
    public bool? HumanIsNewGradFriendly { get; set; }
    public string? HumanCategory { get; set; }
    public DateTime? LabeledAt { get; set; }
}
