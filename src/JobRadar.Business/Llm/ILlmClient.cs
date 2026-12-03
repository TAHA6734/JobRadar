namespace JobRadar.Business.Llm;

/// <param name="JsonSchema">JSON schema (object) the answer must follow.</param>
public record LlmRequest(string System, string User, string JsonSchema, int MaxTokens);

public record LlmResponse(string Json, string Model, int InputTokens, int OutputTokens, int LatencyMs);

/// <summary>Provider-agnostic: any implementation returns one JSON document that follows the schema as best it can.</summary>
public interface ILlmClient
{
    Task<LlmResponse> GenerateStructuredAsync(LlmRequest request, CancellationToken ct);
}

/// <summary>The call itself failed (transport, auth, refusal); tokens may still have been spent.</summary>
public class LlmCallException(string message, int inputTokens = 0, int outputTokens = 0, int latencyMs = 0, Exception? inner = null)
    : Exception(message, inner)
{
    public int InputTokens { get; } = inputTokens;
    public int OutputTokens { get; } = outputTokens;
    public int LatencyMs { get; } = latencyMs;
}
