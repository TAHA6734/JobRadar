using System.Text;
using Google.Apis.Gmail.v1.Data;

namespace JobRadar.Business.Collectors.LinkedInEmail;

public static class GmailBodyReader
{
    /// <summary>First text/plain part (depth-first), decoded from base64url. HTML is never used.</summary>
    public static string? GetPlainText(MessagePart? part)
    {
        if (part is null) return null;

        if (string.Equals(part.MimeType, "text/plain", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrEmpty(part.Filename)
            && !string.IsNullOrEmpty(part.Body?.Data))
            return Decode(part.Body.Data);

        foreach (var child in part.Parts ?? [])
        {
            var text = GetPlainText(child);
            if (text is not null) return text;
        }
        return null;
    }

    private static string Decode(string base64Url)
    {
        var s = base64Url.Replace('-', '+').Replace('_', '/');
        s = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(s));
    }
}
