namespace JobRadar.Entity;

public enum AgentRunStatus { Pending, Running, Completed, Failed }

/// <summary>One Application Assistant run for one job. The API creates it as Pending; the Worker processes it.</summary>
public class AgentRun
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public AgentRunStatus Status { get; set; } = AgentRunStatus.Pending;
    public string Model { get; set; } = "";
    public string PromptVersion { get; set; } = "";
    public int StepCount { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int WebSearchCount { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    /// <summary>Turkish, user-facing reason when Status = Failed.</summary>
    public string? Error { get; set; }
    /// <summary>Structured report (camelCase JSON) when Status = Completed.</summary>
    public string? ReportJson { get; set; }
}

/// <summary>Trace: one tool call of the model with its short result.</summary>
public class AgentStep
{
    public int Id { get; set; }
    public int RunId { get; set; }
    public int Index { get; set; }
    public required string ToolName { get; set; }
    public string ArgsJson { get; set; } = "";
    public string ResultSummary { get; set; } = "";
    public bool IsError { get; set; }
    /// <summary>Tokens of the model turn that produced this call (shared by parallel calls of one turn: only the first carries them).</summary>
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public DateTime CreatedAt { get; set; }
}
