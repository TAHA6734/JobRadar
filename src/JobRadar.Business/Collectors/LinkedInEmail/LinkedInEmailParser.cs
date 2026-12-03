using System.Text.RegularExpressions;
using JobRadar.Entity;

namespace JobRadar.Business.Collectors.LinkedInEmail;

public static partial class LinkedInEmailParser
{
    public const string Source = "LinkedInEmail";

    private static readonly string[] Markers = ["İş ilanını görüntüleyin:", "View job:"];

    [GeneratedRegex(@"/jobs/view/(\d+)")]
    private static partial Regex JobIdRegex();

    [GeneratedRegex(@"^-{3,}$")]
    private static partial Regex SeparatorRegex();

    /// <summary>
    /// For each marker line, walk upwards over blank-line separated paragraphs (never past the previous marker
    /// or a '---' separator). In each paragraph, lines with a link are dropped; the first (nearest) paragraph with
    /// at least 3 lines left is the card: its LAST 3 lines are title, company, location.
    /// Only marker lines create jobs, so other /jobs/view/ links (e.g. the reference job) are ignored.
    /// </summary>
    public static List<JobPosting> Parse(string plainText, DateTime emailDate)
    {
        var lines = plainText.Split('\n').Select(l => l.Trim()).ToList();
        var jobs = new List<JobPosting>();
        var seen = new HashSet<string>();
        var regionStart = 0; // first line after the previous marker / separator

        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (SeparatorRegex().IsMatch(line)) { regionStart = i + 1; continue; }
            if (!Markers.Any(m => line.Contains(m, StringComparison.OrdinalIgnoreCase))) continue;

            var match = JobIdRegex().Match(line);
            var markerEnd = i;
            if (!match.Success)
            {
                // The link may sit on the next non-empty line.
                var next = NextNonEmpty(lines, i + 1);
                if (next >= 0)
                {
                    match = JobIdRegex().Match(lines[next]);
                    if (match.Success) markerEnd = next;
                }
            }

            var card = FindCard(lines, regionStart, i);
            regionStart = markerEnd + 1;
            i = markerEnd;
            if (!match.Success || card is null) continue;

            var id = match.Groups[1].Value;
            if (!seen.Add(id)) continue;

            jobs.Add(new JobPosting
            {
                Source = Source,
                ExternalId = id,
                // Rebuilt from the id: query strings / tracking tokens are never stored.
                ExternalUrl = $"https://www.linkedin.com/jobs/view/{id}",
                Title = card[0],
                Company = card[1],
                Location = card[2],
                Description = null,
                PostedAt = emailDate,
                CollectedAt = DateTime.UtcNow,
            });
        }
        return jobs;
    }

    /// <summary>Last 3 link-free lines of the nearest paragraph above <paramref name="markerIndex"/> that has at least 3.</summary>
    private static List<string>? FindCard(List<string> lines, int regionStart, int markerIndex)
    {
        // Digest format: no blank lines inside the card, so anchor on the location line instead.
        var byLocation = FindCardByLocation(lines, regionStart, markerIndex);
        if (byLocation is not null) return byLocation;

        var end = markerIndex - 1; // the marker line itself is never part of a paragraph
        while (end >= regionStart)
        {
            if (lines[end].Length == 0) { end--; continue; }

            var start = end;
            while (start - 1 >= regionStart && lines[start - 1].Length > 0) start--;

            var kept = lines.Skip(start).Take(end - start + 1)
                .Where(l => !l.Contains("http://", StringComparison.OrdinalIgnoreCase)
                         && !l.Contains("https://", StringComparison.OrdinalIgnoreCase)
                         && !Markers.Any(m => l.Contains(m, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (kept.Count >= 3) return kept.TakeLast(3).ToList();

            end = start - 1;
        }
        return null;
    }

    private static readonly string[] LocationContains = ["Uzaktan", "Remote", "Hibrit", "Hybrid"];

    private static bool LooksLikeLocation(string l) =>
        l.EndsWith("Türkiye", StringComparison.OrdinalIgnoreCase)
        || l.EndsWith("Turkey", StringComparison.OrdinalIgnoreCase)
        || l.StartsWith("Greater ", StringComparison.OrdinalIgnoreCase)
        || LocationContains.Any(k => l.Contains(k, StringComparison.OrdinalIgnoreCase));

    /// <summary>Nearest link-free location-like line above the marker; company is the line above it, title the one above that.</summary>
    private static List<string>? FindCardByLocation(List<string> lines, int regionStart, int markerIndex)
    {
        var nonEmpty = new List<string>(); // nearest first
        for (var j = markerIndex - 1; j >= regionStart; j--)
            if (lines[j].Length > 0) nonEmpty.Add(lines[j]);

        var loc = nonEmpty.FindIndex(l => !l.Contains("http", StringComparison.OrdinalIgnoreCase) && LooksLikeLocation(l));
        if (loc < 0 || loc + 2 >= nonEmpty.Count) return null;
        return [nonEmpty[loc + 2], nonEmpty[loc + 1], nonEmpty[loc]];
    }

    private static int NextNonEmpty(List<string> lines, int from)
    {
        for (var i = from; i < lines.Count; i++)
            if (lines[i].Length > 0) return i;
        return -1;
    }
}
