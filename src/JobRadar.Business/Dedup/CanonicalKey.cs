using System.Text.RegularExpressions;

namespace JobRadar.Business.Dedup;

public static partial class CanonicalKey
{
    // JSearch apply links look like .../jobs/view/software-engineer-new-grad-at-dream-games-3976007336
    // (id at the end of the slug); email/comm links look like .../jobs/view/4326350986/.
    [GeneratedRegex(@"linkedin\.com/(?:comm/)?jobs/view/(?:[^/?#]*-)?(\d{6,})(?:[/?#]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex LinkedInJobUrl();

    /// <summary>Same real-world job from different sources must produce the same key.</summary>
    public static string For(string source, string externalId, string? externalUrl)
    {
        if (source == "LinkedInEmail") return $"li:{externalId}";

        var m = externalUrl is null ? Match.Empty : LinkedInJobUrl().Match(externalUrl);
        if (m.Success) return $"li:{m.Groups[1].Value}";

        return source == "JSearch" ? $"js:{externalId}" : $"{source.ToLowerInvariant()}:{externalId}";
    }
}
