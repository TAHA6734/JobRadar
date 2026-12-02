using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Gmail.v1;
using Google.Apis.Util.Store;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Collectors.LinkedInEmail;

public class GmailReauthRequiredException(string message) : Exception(message);

public class GmailAuth(IOptions<GmailOptions> options)
{
    private const string UserId = "user";
    private static readonly string[] Scopes = [GmailService.Scope.GmailReadonly];

    private GmailOptions O => options.Value;

    private ClientSecrets LoadSecrets()
    {
        if (string.IsNullOrWhiteSpace(O.CredentialsPath) || string.IsNullOrWhiteSpace(O.TokenDirectory))
            throw new InvalidOperationException("Gmail:CredentialsPath and Gmail:TokenDirectory must be set (user-secrets).");
        using var stream = File.OpenRead(O.CredentialsPath);
        return GoogleClientSecrets.FromStream(stream).Secrets;
    }

    /// <summary>Background use: never opens a browser; throws if there is no stored token.</summary>
    public async Task<UserCredential> GetCredentialAsync(CancellationToken ct)
    {
        var flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = LoadSecrets(),
            Scopes = Scopes,
            DataStore = new FileDataStore(O.TokenDirectory, fullPath: true),
        });
        var token = await flow.LoadTokenAsync(UserId, ct);
        if (token is null)
            throw new GmailReauthRequiredException("No stored Gmail token.");
        return new UserCredential(flow, UserId, token);
    }

    /// <summary>One-off interactive login (opens the browser, stores the token).</summary>
    public Task LoginInteractiveAsync(CancellationToken ct) =>
        GoogleWebAuthorizationBroker.AuthorizeAsync(LoadSecrets(), Scopes, UserId, ct,
            new FileDataStore(O.TokenDirectory, fullPath: true));
}
