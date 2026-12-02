namespace JobRadar.Business.Collectors.LinkedInEmail;

public class GmailOptions
{
    public const string Section = "Gmail";

    /// <summary>OAuth client JSON (outside the repo, from user-secrets).</summary>
    public string CredentialsPath { get; set; } = "";

    /// <summary>Folder for the OAuth token (outside the repo, from user-secrets).</summary>
    public string TokenDirectory { get; set; } = "";

    public string Query { get; set; } =
        "from:(jobalerts-noreply@linkedin.com OR jobs-noreply@linkedin.com) newer_than:2d";

    public int MaxMessagesPerRun { get; set; } = 50;
}
