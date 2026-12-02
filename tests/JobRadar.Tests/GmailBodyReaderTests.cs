using System.Text;
using Google.Apis.Gmail.v1.Data;
using JobRadar.Business.Collectors.LinkedInEmail;

namespace JobRadar.Tests;

public class GmailBodyReaderTests
{
    private static string B64Url(string s) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(s)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static MessagePart Part(string mime, string body) =>
        new() { MimeType = mime, Body = new MessagePartBody { Data = B64Url(body) } };

    [Fact]
    public void Returns_text_plain_from_multipart_and_ignores_html()
    {
        // "ÿþ??>>" style bytes force '-' and '_' into the base64url output.
        var plain = "İş ilanını görüntüleyin: ÿÿÿ ??>> şğü";
        Assert.Matches("[-_]", B64Url(plain));

        var root = new MessagePart
        {
            MimeType = "multipart/alternative",
            Parts = [Part("text/html", "<b>html</b>"), Part("text/plain", plain)],
        };

        Assert.Equal(plain, GmailBodyReader.GetPlainText(root));
    }

    [Fact]
    public void Finds_text_plain_in_nested_parts()
    {
        var root = new MessagePart
        {
            MimeType = "multipart/mixed",
            Parts = [new MessagePart { MimeType = "multipart/alternative", Parts = [Part("text/plain", "nested")] }],
        };
        Assert.Equal("nested", GmailBodyReader.GetPlainText(root));
    }

    [Fact]
    public void Returns_null_without_text_plain()
    {
        var root = new MessagePart { MimeType = "multipart/alternative", Parts = [Part("text/html", "<b>x</b>")] };
        Assert.Null(GmailBodyReader.GetPlainText(root));
        Assert.Null(GmailBodyReader.GetPlainText(null));
    }
}
