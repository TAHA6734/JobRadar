namespace JobRadar.Business.Llm;

public class LlmOptions
{
    public const string Section = "Llm";

    public string Model { get; set; } = "claude-haiku-5-5";
    /// <summary>USD per million tokens. Haiku 5.5 list price for prompts up to 100K tokens; update when the model or pricing changes.</summary>
    public decimal InputPricePerMTok { get; set; } = 0.10m;
    public decimal OutputPricePerMTok { get; set; } = 0.50m;

    public decimal MonthlyBudgetUsd { get; set; } = 2m;
    public int MaxJobsPerRun { get; set; } = 30;
    public int MaxDescriptionChars { get; set; } = 6000;
    public int MaxOutputTokens { get; set; } = 2000;
    /// <summary>File name under prompts/ (copied next to the binaries). The version is the "vN" token in the name.</summary>
    public string PromptFile { get; set; } = "classifier.v2.md";
    public string CandidateProfile { get; set; } = "";

    /// <summary>From user-secrets: dotnet user-secrets set "Llm:ApiKey" "&lt;key&gt;". Never in appsettings.</summary>
    public string ApiKey { get; set; } = "";
}
