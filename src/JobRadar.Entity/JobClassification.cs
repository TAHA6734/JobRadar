namespace JobRadar.Entity;

/// <summary>One LLM verdict for a job. Unique per (JobId, Model, PromptVersion, InputHadDescription): the cache and the history (a later description adds a row).</summary>
public class JobClassification
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public required string Model { get; set; }
    public required string PromptVersion { get; set; }
    public bool IsNewGradFriendly { get; set; }
    public required string Category { get; set; }
    public int FitScore { get; set; }
    public required string Summary { get; set; }
    public required string Reasoning { get; set; }
    /// <summary>Null for prompt v1 rows (field did not exist).</summary>
    public bool? IsSoftwareRole { get; set; }
    /// <summary>"low" | "medium" | "high"; null for prompt v1 rows.</summary>
    public string? Confidence { get; set; }
    /// <summary>JSON array of strings.</summary>
    public string TechStack { get; set; } = "[]";
    /// <summary>False when only title/company/location were available (e.g. LinkedIn-mail-only jobs).</summary>
    public bool InputHadDescription { get; set; }
    public DateTime CreatedAt { get; set; }
}
