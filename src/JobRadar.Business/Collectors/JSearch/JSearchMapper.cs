using System.Globalization;
using System.Text.Json;
using JobRadar.Entity;

namespace JobRadar.Business.Collectors.JSearch;

public static class JSearchMapper
{
    public const string Source = "JSearch";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public static JSearchResponse? Deserialize(string json) =>
        JsonSerializer.Deserialize<JSearchResponse>(json, Json);

    /// <summary>Jobs without any usable id are skipped; duplicates within the response are dropped.</summary>
    public static List<JobPosting> Map(JSearchResponse? response, DateTime? collectedAt = null)
    {
        var now = collectedAt ?? DateTime.UtcNow;
        var seen = new HashSet<string>();
        var result = new List<JobPosting>();

        foreach (var j in response?.Data?.Jobs ?? [])
        {
            var id = !string.IsNullOrWhiteSpace(j.JobUid) ? j.JobUid : j.JobId;
            if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) continue;

            result.Add(new JobPosting
            {
                Source = Source,
                ExternalId = id,
                ExternalUrl = j.JobApplyLink ?? j.JobGoogleLink ?? "",
                Title = j.JobTitle ?? "",
                Company = j.EmployerName,
                // job_country is unreliable (says "US" for Istanbul); job_location is correct.
                Location = j.JobLocation ?? "",
                Description = j.JobDescription,
                PostedAt = DateTime.TryParse(j.JobPostedAtDatetimeUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : null,
                CollectedAt = now,
            });
        }
        return result;
    }
}
