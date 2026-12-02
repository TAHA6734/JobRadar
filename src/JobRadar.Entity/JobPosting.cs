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
}
