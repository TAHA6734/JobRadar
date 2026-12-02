using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Gmail.v1;
using static Google.Apis.Gmail.v1.UsersResource.MessagesResource;
using Google.Apis.Services;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Collectors.LinkedInEmail;

public class GmailCollector(
    JobRadarDbContext db, GmailAuth auth, IOptions<GmailOptions> options, ILogger<GmailCollector> log)
    : IJobCollector
{
    public const string ReauthError = "GMAIL_REAUTH_REQUIRED";

    public string Source => LinkedInEmailParser.Source;
    public TimeSpan MinInterval => TimeSpan.FromHours(3);
    public int? MonthlyRequestLimit => null;

    public async Task<CollectResult> CollectAsync(CancellationToken ct)
    {
        var o = options.Value;
        var jobs = new List<JobPosting>();
        var seen = new HashSet<string>();
        var processed = new List<ProcessedMessage>();
        var requests = 0;
        string? error = null;

        try
        {
            var credential = await auth.GetCredentialAsync(ct);
            using var gmail = new GmailService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "JobRadar",
            });

            var list = gmail.Users.Messages.List("me");
            list.Q = o.Query;
            list.MaxResults = o.MaxMessagesPerRun;
            requests++;
            var ids = (await list.ExecuteAsync(ct)).Messages?.Select(m => m.Id).ToList() ?? [];

            var done = (await db.ProcessedEmails.Where(p => ids.Contains(p.MessageId))
                .Select(p => p.MessageId).ToListAsync(ct)).ToHashSet();

            foreach (var id in ids.Where(id => !done.Contains(id)))
            {
                var get = gmail.Users.Messages.Get("me", id);
                get.Format = GetRequest.FormatEnum.Full;
                requests++;
                var message = await get.ExecuteAsync(ct);

                var text = GmailBodyReader.GetPlainText(message.Payload);
                var emailDate = message.InternalDate is { } ms
                    ? DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime
                    : DateTime.UtcNow;
                var parsed = text is null ? [] : LinkedInEmailParser.Parse(text, emailDate);

                // Mails with no jobs are marked processed too, so they are not re-read every run.
                if (parsed.Count == 0)
                    log.LogWarning("Gmail message {MessageId} yielded 0 jobs ({Reason}); marking as processed",
                        id, text is null ? "no text/plain part" : "no job blocks found");

                processed.Add(new ProcessedMessage(id, parsed.Count));
                jobs.AddRange(parsed.Where(j => seen.Add(j.ExternalId)));
            }
            log.LogInformation("Gmail: {New} new messages, {Jobs} jobs", processed.Count, jobs.Count);
        }
        catch (GmailReauthRequiredException)
        {
            error = ReauthError;
            LogReauth();
        }
        catch (TokenResponseException e)
        {
            error = ReauthError;
            LogReauth(e.Error?.Error);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Gmail collection failed");
            error = e.Message;
        }

        return new CollectResult(jobs, requests, error, processed);
    }

    private void LogReauth(string? reason = null) =>
        log.LogWarning("Gmail authorization is missing or expired{Reason}. Run: dotnet run --project src/JobRadar.Worker -- gmail-login",
            reason is null ? "" : $" ({reason})");
}
