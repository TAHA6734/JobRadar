using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace JobRadar.Business.Filtering;

public static class TextFold
{
    /// <summary>
    /// Culture-independent, length-preserving folding so indexes in the folded text map back to the original:
    /// İ I ı i → i, ç ğ ö ş ü → c g o s u, then lower-case. "KIDEMLİ", "Kıdemli" and "kidemli" all become "kidemli".
    /// </summary>
    public static string Fold(string text) =>
        string.Create(text.Length, text, static (span, src) =>
        {
            for (var i = 0; i < src.Length; i++)
            {
                span[i] = src[i] switch
                {
                    'İ' or 'I' or 'ı' => 'i',
                    'Ç' or 'ç' => 'c',
                    'Ğ' or 'ğ' => 'g',
                    'Ö' or 'ö' => 'o',
                    'Ş' or 'ş' => 's',
                    'Ü' or 'ü' => 'u',
                    var c => char.ToLowerInvariant(c),
                };
            }
        });

    private static readonly ConcurrentDictionary<string, Regex> Cache = new();

    /// <summary>First term that matches <paramref name="foldedText"/> on word boundaries, as (start, length) in that text.</summary>
    public static (int Start, int Length)? FindTerm(string foldedText, IEnumerable<string> terms)
    {
        foreach (var raw in terms)
        {
            var m = TermRegex(raw).Match(foldedText);
            if (m.Success) return (m.Index, m.Length);
        }
        return null;
    }

    private static Regex TermRegex(string raw) => Cache.GetOrAdd(raw, static t =>
    {
        var wildcard = t.EndsWith('*');
        var term = Regex.Escape(Fold(wildcard ? t[..^1] : t.Trim()));
        var pattern = @"(?<![\p{L}\p{N}])" + term + (wildcard ? @"\p{L}*" : @"(?![\p{L}\p{N}])");
        return new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.Compiled);
    });
}
