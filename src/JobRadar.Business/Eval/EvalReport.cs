using System.Globalization;
using System.Text;
using JobRadar.Entity;

namespace JobRadar.Business.Eval;

/// <param name="Baseline">Classification of the same job by an older prompt version (same model), if any.</param>
public record EvalRow(
    int JobId, string Title, string? Company, bool HumanNewGrad, string HumanCategory,
    FilterStatus RuleStatus, JobClassification? Llm,
    bool? HumanIsSoftwareRole = null, bool HadDescription = true, JobClassification? Baseline = null);

public record EvalRunInfo(DateTime Date, string Model, string PromptVersion, int CallsMade, int InputTokens, int OutputTokens, decimal CostUsd, bool BudgetStopped);

public record MethodMetrics(Confusion Rule, Confusion Llm, Confusion Combined);

public record VersionComparison(
    string BaselineVersion, string CurrentVersion, int N, Confusion Baseline, Confusion Current,
    int WrongToRight, int RightToWrong, IReadOnlyList<EvalRow> Changed);

public record EvalResult(
    int N, int LlmN, int RulePendingExcluded,
    MethodMetrics All, MethodMetrics WithDescription, MethodMetrics WithoutDescription, int NWithDescription, int NWithoutDescription,
    Confusion SoftwareRole, CategoryReport Category, IReadOnlyList<EvalRow> LlmMistakes, VersionComparison? Comparison, EvalRunInfo Run)
{
    public Confusion Rule => All.Rule;
    public Confusion Llm => All.Llm;
    public Confusion Combined => All.Combined;
}

public static class EvalReport
{
    public const int MinSample = 50;

    private static MethodMetrics Methods(IReadOnlyList<EvalRow> rows)
    {
        var withLlm = rows.Where(r => r.Llm is not null).ToList();
        var ruleRows = rows.Where(r => r.RuleStatus != FilterStatus.Pending).ToList();
        var both = withLlm.Where(r => r.RuleStatus != FilterStatus.Pending).ToList();
        return new MethodMetrics(
            EvalMetrics.Binary(ruleRows.Select(r => (r.HumanNewGrad, r.RuleStatus == FilterStatus.Passed))),
            EvalMetrics.Binary(withLlm.Select(r => (r.HumanNewGrad, r.Llm!.IsNewGradFriendly))),
            EvalMetrics.Binary(both.Select(r => (r.HumanNewGrad, r.RuleStatus == FilterStatus.Passed && r.Llm!.IsNewGradFriendly))));
    }

    public static EvalResult Compute(IReadOnlyList<EvalRow> rows, EvalRunInfo run, string? baselineVersion = null)
    {
        var withLlm = rows.Where(r => r.Llm is not null).ToList();
        var soft = withLlm.Where(r => r.Llm!.IsSoftwareRole is not null && r.HumanIsSoftwareRole is not null).ToList();

        VersionComparison? cmp = null;
        var both = withLlm.Where(r => r.Baseline is not null).ToList();
        if (baselineVersion is not null && both.Count > 0)
        {
            var changed = both.Where(r => r.Baseline!.IsNewGradFriendly != r.Llm!.IsNewGradFriendly).ToList();
            cmp = new VersionComparison(baselineVersion, run.PromptVersion, both.Count,
                EvalMetrics.Binary(both.Select(r => (r.HumanNewGrad, r.Baseline!.IsNewGradFriendly))),
                EvalMetrics.Binary(both.Select(r => (r.HumanNewGrad, r.Llm!.IsNewGradFriendly))),
                changed.Count(r => r.Llm!.IsNewGradFriendly == r.HumanNewGrad),
                changed.Count(r => r.Baseline!.IsNewGradFriendly == r.HumanNewGrad),
                changed);
        }

        var desc = rows.Where(r => r.HadDescription).ToList();
        var noDesc = rows.Where(r => !r.HadDescription).ToList();
        return new EvalResult(
            rows.Count, withLlm.Count, rows.Count(r => r.RuleStatus == FilterStatus.Pending),
            Methods(rows), Methods(desc), Methods(noDesc), desc.Count, noDesc.Count,
            EvalMetrics.Binary(soft.Select(r => (r.HumanIsSoftwareRole!.Value, r.Llm!.IsSoftwareRole!.Value))),
            EvalMetrics.Category(withLlm.Select(r => (r.HumanCategory, r.Llm!.Category))),
            withLlm.Where(r => r.Llm!.IsNewGradFriendly != r.HumanNewGrad || r.Llm.Category != r.HumanCategory
                               || (r.Llm.IsSoftwareRole is { } s && r.HumanIsSoftwareRole is { } h && s != h)).ToList(),
            cmp, run);
    }

    private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

    private static void Header(StringBuilder sb) =>
        sb.AppendLine("| Yöntem | n | TP | FP | FN | TN | Precision | Recall | F1 | Accuracy |").AppendLine("|---|---|---|---|---|---|---|---|---|---|");

    private static void Row(StringBuilder sb, string name, Confusion c) => sb.AppendLine(string.Create(Ci,
        $"| {name} | {c.N} | {c.TP} | {c.FP} | {c.FN} | {c.TN} | {c.Precision:F3} | {c.Recall:F3} | {c.F1:F3} | {c.Accuracy:F3} |"));

    private static void Table(StringBuilder sb, MethodMetrics m)
    {
        Header(sb);
        Row(sb, "Kural filtresi (Passed = uygun)", m.Rule);
        Row(sb, "LLM", m.Llm);
        Row(sb, "Kural + LLM (ikisi de uygun)", m.Combined);
    }

    public static string ToMarkdown(EvalResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Eval {r.Run.Date:yyyy-MM-dd}").AppendLine();
        sb.AppendLine($"**n = {r.N}** insan etiketli ilan (LLM sonucu olan: {r.LlmN}).").AppendLine();
        if (Math.Min(r.N, r.LlmN) < MinSample)
            sb.AppendLine($"> Uyarı: Örneklem küçük, sonuçlar yönlendirici değil (n < {MinSample}).").AppendLine();
        sb.AppendLine($"- Model: `{r.Run.Model}`").AppendLine($"- Prompt sürümü: `{r.Run.PromptVersion}`");
        if (r.RulePendingExcluded > 0) sb.AppendLine($"- Kural durumu Pending olan {r.RulePendingExcluded} ilan kural ve kural+LLM satırlarına dahil edilmedi.");
        if (r.N - r.LlmN > 0) sb.AppendLine($"- LLM sonucu olmayan {r.N - r.LlmN} ilan LLM satırlarına dahil edilmedi{(r.Run.BudgetStopped ? " (aylık bütçe doldu)" : "")}.");

        sb.AppendLine().AppendLine("## isNewGradFriendly (pozitif = yeni mezuna uygun)").AppendLine();
        Table(sb, r.All);

        sb.AppendLine().AppendLine("### Açıklaması olan ilanlar").AppendLine().AppendLine($"İlan sayısı: {r.NWithDescription}").AppendLine();
        Table(sb, r.WithDescription);
        sb.AppendLine().AppendLine("### Açıklaması olmayan ilanlar (yalnızca başlık ve şirket)").AppendLine().AppendLine($"İlan sayısı: {r.NWithoutDescription}").AppendLine();
        Table(sb, r.WithoutDescription);

        sb.AppendLine().AppendLine("## isSoftwareRole (pozitif = yazılım işi, LLM'e karşı insan)").AppendLine();
        Header(sb);
        Row(sb, "LLM", r.SoftwareRole);

        sb.AppendLine().AppendLine("## Kategori").AppendLine();
        sb.AppendLine(string.Create(Ci, $"Doğruluk: {r.Category.Accuracy:F3} (n = {r.Category.N})")).AppendLine();
        var cats = JobCategories.All;
        sb.AppendLine("Satır = insan etiketi, sütun = LLM tahmini.").AppendLine();
        sb.AppendLine("| | " + string.Join(" | ", cats) + " |").AppendLine("|---|" + string.Concat(cats.Select(_ => "---|")));
        foreach (var a in cats)
            sb.AppendLine($"| {a} | " + string.Join(" | ", cats.Select(p => r.Category.Matrix.GetValueOrDefault((a, p)))) + " |");

        if (r.Comparison is { } c)
        {
            sb.AppendLine().AppendLine($"## Sürüm karşılaştırması: {c.BaselineVersion} ve {c.CurrentVersion}").AppendLine();
            sb.AppendLine($"Her iki sürümle de sınıflandırılmış {c.N} ilan üzerinde, aynı insan etiketleriyle. Yalnızca isNewGradFriendly karşılaştırılır: kategori listesi sürümler arasında değiştiği için kategori doğruluğu karşılaştırılamaz.").AppendLine();
            Header(sb);
            Row(sb, $"LLM {c.BaselineVersion}", c.Baseline);
            Row(sb, $"LLM {c.CurrentVersion}", c.Current);
            sb.AppendLine().AppendLine($"Yanlıştan doğruya dönen: {c.WrongToRight}. Doğrudan yanlışa dönen: {c.RightToWrong}.").AppendLine();
            if (c.Changed.Count == 0) sb.AppendLine("Kararı değişen ilan yok.");
            foreach (var m in c.Changed)
            {
                sb.AppendLine($"- **{m.Title}** ({m.Company ?? "?"}), #{m.JobId}");
                sb.AppendLine($"  - İnsan: uygun={m.HumanNewGrad}");
                sb.AppendLine($"  - {c.BaselineVersion}: uygun={m.Baseline!.IsNewGradFriendly}; {c.CurrentVersion}: uygun={m.Llm!.IsNewGradFriendly}, güven={m.Llm.Confidence ?? "?"}");
                sb.AppendLine($"  - Gerekçe ({c.CurrentVersion}): {m.Llm.Reasoning}");
            }
        }

        sb.AppendLine().AppendLine("## LLM'in yanıldığı ilanlar").AppendLine();
        if (r.LlmMistakes.Count == 0) sb.AppendLine("Yok.");
        foreach (var m in r.LlmMistakes)
        {
            sb.AppendLine($"- **{m.Title}** ({m.Company ?? "?"}), #{m.JobId}{(m.HadDescription ? "" : " (açıklamasız)")}");
            sb.AppendLine($"  - İnsan: uygun={m.HumanNewGrad}, kategori={m.HumanCategory}, yazılım={m.HumanIsSoftwareRole?.ToString() ?? "?"}");
            sb.AppendLine($"  - LLM: uygun={m.Llm!.IsNewGradFriendly}, kategori={m.Llm.Category}, yazılım={m.Llm.IsSoftwareRole?.ToString() ?? "?"}, puan={m.Llm.FitScore}, güven={m.Llm.Confidence ?? "?"}");
            sb.AppendLine($"  - Gerekçe: {m.Llm.Reasoning}");
        }

        sb.AppendLine().AppendLine("## Maliyet (bu eval çalışması)").AppendLine();
        sb.AppendLine(string.Create(Ci, $"- LLM çağrısı: {r.Run.CallsMade}, giriş {r.Run.InputTokens} token, çıkış {r.Run.OutputTokens} token, tahmini maliyet ${r.Run.CostUsd:F4}"));
        sb.AppendLine("- Daha önce sınıflandırılmış ilanlar önbellekten okunur, bu çalışmada yeniden ücretlendirilmez.");
        return sb.ToString();
    }
}
