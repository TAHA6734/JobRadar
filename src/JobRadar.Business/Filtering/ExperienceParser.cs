using System.Text.RegularExpressions;

namespace JobRadar.Business.Filtering;

/// <param name="MinYears">Largest minimum-years requirement found, or null if none.</param>
/// <param name="HasZeroLowerBound">A match like "0-2 yıl" / "0–2 years" exists: the job accepts beginners.</param>
public record ExperienceInfo(int? MinYears, bool HasZeroLowerBound);

public static partial class ExperienceParser
{
    private const int ContextChars = 80;
    private const int QualifierChars = 25;

    private static readonly string[] ContextWords = ["deneyim", "tecrube", "experience"];
    private static readonly string[] UpperBoundWords = ["en fazla", "en cok", "maksimum", "maximum", "at most", "up to", "max "];

    // Runs on folded text ("yıl" → "yil"). "yildir", "yilinda", "yilini" are excluded by the trailing letter check;
    // "(?<![\d,.])" stops "2,000" or "2017" from yielding a number.
    [GeneratedRegex(@"(?<![\d,.])(\d{1,2})(?:\s*(?:-|–|—|to|ila)\s*(\d{1,2}))?\s*(\+)?\s*(?:yil(?:lik)?|years?)(?![\p{L}])",
        RegexOptions.CultureInvariant)]
    private static partial Regex YearsRegex();

    public static ExperienceInfo Parse(string description)
    {
        var text = TextFold.Fold(description);
        int? min = null;
        var zero = false;

        foreach (Match m in YearsRegex().Matches(text))
        {
            var from = Math.Max(0, m.Index - ContextChars);
            var to = Math.Min(text.Length, m.Index + m.Length + ContextChars);
            var window = text[from..to];
            if (!ContextWords.Any(window.Contains)) continue; // "20 years of warranty" is not experience

            var before = text[Math.Max(0, m.Index - QualifierChars)..m.Index];
            if (UpperBoundWords.Any(before.Contains)) continue; // "en fazla 1 yıl": a maximum, not a requirement

            var lower = int.Parse(m.Groups[1].Value);
            if (lower == 0) zero = true;
            min = Math.Max(min ?? 0, lower);
        }
        return new ExperienceInfo(min, zero);
    }
}
