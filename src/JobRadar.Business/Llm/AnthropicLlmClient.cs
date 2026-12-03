using System.Diagnostics;
using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Llm;

/// <summary>Official Anthropic SDK; the answer is constrained with structured outputs (output_config.format).</summary>
public class AnthropicLlmClient(IOptions<LlmOptions> options) : ILlmClient
{
    private AnthropicClient? _client;

    public async Task<LlmResponse> GenerateStructuredAsync(LlmRequest request, CancellationToken ct)
    {
        var o = options.Value;
        // Validated lazily so commands that never call the LLM (reprocess, gmail-login) work without a key.
        if (string.IsNullOrWhiteSpace(o.ApiKey))
            throw new InvalidOperationException("Llm:ApiKey is missing. Set it with: dotnet user-secrets set \"Llm:ApiKey\" \"<key>\" --project src/JobRadar.Worker");
        _client ??= new AnthropicClient { ApiKey = o.ApiKey };

        var schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(request.JsonSchema)!;
        var sw = Stopwatch.StartNew();
        Message response;
        try
        {
            response = await _client.Messages.Create(new MessageCreateParams
            {
                Model = o.Model,
                MaxTokens = request.MaxTokens,
                System = request.System,
                Messages = [new UserMessageParam { Content = request.User }],
                // Classification is simple: low effort keeps thinking (billed as output) small.
                OutputConfig = new OutputConfig { Effort = Effort.Low, Format = new JsonOutputFormat { Schema = schema } },
            }, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new LlmCallException(e.Message, latencyMs: (int)sw.ElapsedMilliseconds, inner: e);
        }
        sw.Stop();

        var inTok = (int)response.Usage.InputTokens;
        var outTok = (int)response.Usage.OutputTokens;
        var ms = (int)sw.ElapsedMilliseconds;
        if (response.StopReason == "refusal")
            throw new LlmCallException("Model refused the request (stop_reason=refusal)", inTok, outTok, ms);
        if (response.StopReason == "max_tokens")
            throw new LlmCallException("Output truncated (stop_reason=max_tokens)", inTok, outTok, ms);

        var text = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        return new LlmResponse(text, o.Model, inTok, outTok, ms);
    }
}
