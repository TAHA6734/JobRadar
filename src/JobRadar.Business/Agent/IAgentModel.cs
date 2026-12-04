namespace JobRadar.Business.Agent;

/// <summary>A client-side tool the model may call (JSON schema as raw JSON).</summary>
/// <summary>Strict = Anthropic strict tool use (grammar-constrained input). Needs additionalProperties:false on every object and all fields required.</summary>
public record AgentToolDef(string Name, string Description, string InputSchemaJson, bool Strict = false);

public record ToolCall(string Id, string Name, string ArgsJson);

public record ToolResult(string CallId, string Content, bool IsError);

/// <summary>ThinkingBlocks: the API reports no separate thinking token count (it is inside OutputTokens), so only the number of thinking blocks is known.</summary>
public record AgentStepResult(IReadOnlyList<ToolCall> Calls, string Text, string StopReason, int InputTokens, int OutputTokens, int ThinkingBlocks = 0);

/// <summary>Provider-agnostic agent model: stateful per run so the SDK message history (thinking, tool_use echo) stays inside the implementation.</summary>
public interface IAgentModel
{
    IAgentSession Start(string system, string userPrompt, IReadOnlyList<AgentToolDef> tools, int maxOutputTokens);
}

public interface IAgentSession
{
    /// <summary>Sends tool results (and an optional plain user note) and returns the next model turn. The first call has neither.</summary>
    Task<AgentStepResult> StepAsync(IReadOnlyList<ToolResult> results, string? userNote, CancellationToken ct);

    /// <summary>Re-sends the same request after a max_tokens stop with a higher output limit. The truncated turn is discarded, not added to the history.</summary>
    Task<AgentStepResult> RetryAsync(int maxOutputTokens, CancellationToken ct);
}

public record WebSource(string Url, string Title);

public record WebSearchResult(string Text, IReadOnlyList<WebSource> Sources, int Requests, int InputTokens, int OutputTokens, string? Error = null);

/// <summary>Runs a web search for an already validated query. It never sees the CV or the posting.</summary>
public interface IWebSearcher
{
    /// <summary>maxSearches = how many searches this call may still run (the run's remaining allowance).</summary>
    Task<WebSearchResult> SearchAsync(string query, int maxSearches, CancellationToken ct);
}
