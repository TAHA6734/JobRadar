using System.Text.Json;
using JobRadar.Entity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Collectors.JSearch;

public class JSearchCollector(HttpClient http, IOptions<JSearchOptions> options, ILogger<JSearchCollector> log)
    : IJobCollector
{
    public string Source => JSearchMapper.Source;
    public TimeSpan MinInterval => TimeSpan.FromHours(24);
    public int? MonthlyRequestLimit => JSearchOptions.MonthlyRequestLimit;

    /// <summary>Relative to the HttpClient BaseAddress (which must end with '/').</summary>
    public static string BuildUrl(JSearchOptions o, string query) =>
        $"{o.SearchPath.TrimStart('/')}?query={Uri.EscapeDataString(query)}&num_pages=1" +
        $"&country={o.Country}&date_posted={o.DatePosted}";

    public async Task<CollectResult> CollectAsync(CancellationToken ct)
    {
        var o = options.Value;
        var queries = o.Queries.Take(JSearchOptions.MaxQueriesPerRun).ToList();
        if (o.Queries.Count > queries.Count)
            log.LogWarning("Only the first {Max} of {Total} JSearch queries are run", queries.Count, o.Queries.Count);

        var jobs = new List<JobPosting>();
        var seen = new HashSet<string>();
        var requests = 0;
        var errors = new List<string>();

        foreach (var q in queries)
        {
            requests++;
            try
            {
                var body = await http.GetStringAsync(BuildUrl(o, q), ct);
                var mapped = JSearchMapper.Map(JSearchMapper.Deserialize(body));
                var added = mapped.Where(m => seen.Add(m.ExternalId)).ToList();
                jobs.AddRange(added);
                log.LogInformation("JSearch query '{Query}': {Count} jobs, {New} new in batch", q, mapped.Count, added.Count);
            }
            catch (Exception e) when (e is HttpRequestException or JsonException)
            {
                log.LogError(e, "JSearch query '{Query}' failed", q);
                errors.Add($"{q}: {e.Message}");
            }
        }
        return new CollectResult(jobs, requests, errors.Count == 0 ? null : string.Join("; ", errors));
    }
}
