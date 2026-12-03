namespace JobRadar.Entity;

/// <summary>Every LLM request attempt (also failed ones); the monthly budget is the sum of EstimatedCostUsd.</summary>
public class LlmCall
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public required string Model { get; set; }
    public required string PromptVersion { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public int LatencyMs { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
}
