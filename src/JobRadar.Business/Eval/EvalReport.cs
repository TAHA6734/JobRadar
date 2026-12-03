using System.Globalization;
using System.Text;
using JobRadar.Entity;

namespace JobRadar.Business.Eval;

public record EvalRow(
    int JobId, string Title, string? Company, bool HumanNewGrad, string HumanCategory,
    FilterStatus RuleStatus, JobClassification? Llm);

public record EvalRunInfo(DateTime Date, string Model, string PromptVersion, int CallsMade, int InputTokens, int OutputTokens, decimal CostUsd, bool BudgetStopped);

public record EvalResult(
    int N, int LlmN, int RulePendingExcluded,
    Confusion Rule, Confusion Llm, Confusion Combined, CategoryReport Category, IReadOnlyList<EvalRow> LlmMistakes, EvalRunInfo Run);

public static class EvalReport
{
    public const int MinSample = 50;

    public static EvalResult Compute(IReadOnlyList<EvalRow> rows, EvalRunInfo run)
    {
        var withLlm = rows.Where(r => r.Llm is not null).ToList();
        var ruleRows = rows.Where(r => r.RuleStatus != FilterStatus.Pending).ToList();
        var both = withLlm.Where(r => r.RuleStatus != FilterStatus.Pending).ToList();

        return new EvalResult(
            rows.Count, withLlm.Count, rows.Count - ruleRows.Count,
            EvalMetrics.Binary(ruleRows.Select(r => (r.HumanNewGrad, r.RuleStatus == FilterStatus.Passed))),
            EvalMetrics.Binary(withLlm.Select(r => (r.HumanNewGrad, r.Llm!.IsNewGradFriendly))),
            EvalMetrics.Binary(both.Select(r => (r.HumanNewGrad, r.RuleStatus == FilterStatus.Passed && r.Llm!.IsNewGradFriendly))),
            EvalMetrics.Category(withLlm.Select(r => (r.HumanCategory, r.Llm!.Category))),
            withLlm.Where(r => r.Llm!.IsNewGradFriendly != r.HumanNewGrad || r.Llm.Category != r.HumanCategory).ToList(),
            run);
    }

    public static string ToMarkdown(EvalResult r)
    {
        var ci = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine($"# Eval {r.Run.Date:yyyy-MM-dd}").AppendLine();
        sb.AppendLine($"**n = {r.N}** insan etiketli ilan (LLM sonucu olan: {r.LlmN}).").AppendLine();
        if (Math.Min(r.N, r.LlmN) < MinSample)
            sb.AppendLine($"> Uyarı: Örneklem küçük, sonuçlar yönlendirici değil (n < {MinSample}).").AppendLine();
        sb.AppendLine($"- Model: `{r.Run.Model}`").AppendLine($"- Prompt sürümü: `{r.Run.PromptVersion}`");
        if (r.RulePendingExcluded > 0) sb.AppendLine($"- Kural durumu Pending olan {r.RulePendingExcluded} ilan kural ve kural+LLM satırlarına dahil edilmedi.");
        if (r.N - r.LlmN > 0) sb.AppendLine($"- LLM sonucu olmayan {r.N - r.LlmN} ilan LLM satırlarına dahil edilmedi{(r.Run.BudgetStopped ? " (aylık bütçe doldu)" : "")}.");
        sb.AppendLine().AppendLine("## isNewGradFriendly (pozitif = yeni mezuna uygun)").AppendLine();
        sb.AppendLine("| Yöntem | n | TP | FP | FN | TN | Precision | Recall | F1 | Accuracy |").AppendLine("|---|---|---|---|---|---|---|---|---|---|");
        void Row(string name, Confusion c) => sb.AppendLine(string.Create(ci,
            $"| {name} | {c.N} | {c.TP} | {c.FP} | {c.FN} | {c.TN} | {c.Precision:F3} | {c.Recall:F3} | {c.F1:F3} | {c.Accuracy:F3} |"));
        Row("Kural filtresi (Passed = uygun)", r.Rule);
        Row("LLM", r.Llm);
        Row("Kural + LLM (ikisi de uygun)", r.Combined);

        sb.AppendLine().AppendLine("## Kategori").AppendLine();
        sb.AppendLine(string.Create(ci, $"Doğruluk: {r.Category.Accuracy:F3} (n = {r.Category.N})")).AppendLine();
        var cats = JobCategories.All;
        sb.AppendLine("Satır = insan etiketi, sütun = LLM tahmini.").AppendLine();
        sb.AppendLine("| | " + string.Join(" | ", cats) + " |").AppendLine("|---|" + string.Concat(cats.Select(_ => "---|")));
        foreach (var a in cats)
            sb.AppendLine($"| {a} | " + string.Join(" | ", cats.Select(p => r.Category.Matrix.GetValueOrDefault((a, p)))) + " |");

        sb.AppendLine().AppendLine("## LLM'in yanıldığı ilanlar").AppendLine();
        if (r.LlmMistakes.Count == 0) sb.AppendLine("Yok.");
        foreach (var m in r.LlmMistakes)
        {
            sb.AppendLine($"- **{m.Title}** ({m.Company ?? "?"}), #{m.JobId}");
            sb.AppendLine($"  - İnsan: uygun={m.HumanNewGrad}, kategori={m.HumanCategory}");
            sb.AppendLine($"  - LLM: uygun={m.Llm!.IsNewGradFriendly}, kategori={m.Llm.Category}, puan={m.Llm.FitScore}");
            sb.AppendLine($"  - Gerekçe: {m.Llm.Reasoning}");
        }

        sb.AppendLine().AppendLine("## Maliyet (bu eval çalışması)").AppendLine();
        sb.AppendLine(string.Create(ci, $"- LLM çağrısı: {r.Run.CallsMade}, giriş {r.Run.InputTokens} token, çıkış {r.Run.OutputTokens} token, tahmini maliyet ${r.Run.CostUsd:F4}"));
        sb.AppendLine("- Daha önce sınıflandırılmış ilanlar önbellekten okunur, bu çalışmada yeniden ücretlendirilmez.");
        return sb.ToString();
    }
}
