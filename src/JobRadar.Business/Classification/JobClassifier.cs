using JobRadar.Business.Llm;
using JobRadar.Entity;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Classification;

public record Attempt(bool Success, string? Error, int InputTokens, int OutputTokens, decimal CostUsd, int LatencyMs);

public record ClassifierOutcome(JobClassification? Result, IReadOnlyList<Attempt> Attempts);

/// <summary>Builds the prompt, calls the LLM, validates the JSON; one retry on unparseable/invalid output. No DB access.</summary>
public class JobClassifier(ILlmClient client, IOptions<LlmOptions> options)
{
    public const int MaxAttempts = 2;

    public async Task<ClassifierOutcome> ClassifyAsync(JobPosting job, Func<bool>? mayCall, CancellationToken ct)
    {
        var o = options.Value;
        var prompt = new PromptBuilder(o);
        var system = prompt.BuildSystem();
        var version = prompt.PromptVersion;
        var schema = ClassifierSchema.For(version);
        var (user, hadDescription) = prompt.BuildUser(job);
        var attempts = new List<Attempt>();

        for (var i = 0; i < MaxAttempts; i++)
        {
            if (mayCall is not null && !mayCall()) break; // budget re-checked before the retry too
            try
            {
                var r = await client.GenerateStructuredAsync(new LlmRequest(system, user, schema, o.MaxOutputTokens), ct);
                var cost = CostCalculator.Estimate(r.InputTokens, r.OutputTokens, o);
                var (data, error) = ClassifierSchema.Validate(r.Json, version);
                attempts.Add(new Attempt(data is not null, error, r.InputTokens, r.OutputTokens, cost, r.LatencyMs));
                if (data is null) continue;

                // Deterministic guard: without a description the model may not claim high confidence.
                var confidence = data.Confidence;
                if (!hadDescription && confidence == "high") confidence = "medium";

                return new ClassifierOutcome(new JobClassification
                {
                    JobId = job.Id, Model = o.Model, PromptVersion = version,
                    IsNewGradFriendly = data.IsNewGradFriendly, Category = data.Category, FitScore = data.FitScore,
                    Summary = data.Summary, Reasoning = data.Reasoning,
                    IsSoftwareRole = data.IsSoftwareRole, Confidence = confidence,
                    TechStack = System.Text.Json.JsonSerializer.Serialize(data.TechStack),
                    InputHadDescription = hadDescription, CreatedAt = DateTime.UtcNow,
                }, attempts);
            }
            catch (LlmCallException e)
            {
                attempts.Add(new Attempt(false, e.Message, e.InputTokens, e.OutputTokens,
                    CostCalculator.Estimate(e.InputTokens, e.OutputTokens, o), e.LatencyMs));
                break; // transport/refusal errors are not retried here; the next run can try again
            }
        }
        return new ClassifierOutcome(null, attempts);
    }
}
