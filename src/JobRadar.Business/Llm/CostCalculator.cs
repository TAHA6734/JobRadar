namespace JobRadar.Business.Llm;

public static class CostCalculator
{
    public static decimal Estimate(int inputTokens, int outputTokens, LlmOptions o) =>
        (inputTokens * o.InputPricePerMTok + outputTokens * o.OutputPricePerMTok) / 1_000_000m;
}
