using JobRadar.Entity;

namespace JobRadar.Business.Dedup;

public static class JobMerger
{
    /// <summary>
    /// Enriches an existing row with a re-seen posting from <paramref name="source"/>.
    /// Filled fields are never overwritten; empty ones are filled; PostedAt keeps the oldest.
    /// </summary>
    public static void Enrich(JobPosting existing, JobPosting incoming, string source, DateTime now)
    {
        FillEmpty(existing, incoming);
        existing.SeenInSources = AddSource(existing.SeenInSources, source);
        existing.LastSeenAt = now;
    }

    /// <summary>Folds a duplicate row into the surviving row (used by reprocess); the caller deletes the loser.</summary>
    public static void MergeDuplicate(JobPosting survivor, JobPosting loser)
    {
        FillEmpty(survivor, loser);

        foreach (var s in Split(loser.SeenInSources).Append(loser.Source))
            survivor.SeenInSources = AddSource(survivor.SeenInSources, s);
        survivor.SeenInSources = AddSource(survivor.SeenInSources, survivor.Source);

        if (loser.FirstSeenAt != default && (survivor.FirstSeenAt == default || loser.FirstSeenAt < survivor.FirstSeenAt))
            survivor.FirstSeenAt = loser.FirstSeenAt;
        if (loser.LastSeenAt > survivor.LastSeenAt) survivor.LastSeenAt = loser.LastSeenAt;

        // Do not lose workflow progress or classification made on the duplicate.
        if (survivor.Status == JobStatus.Yeni && loser.Status != JobStatus.Yeni) survivor.Status = loser.Status;
        survivor.IsNewGradFriendly ??= loser.IsNewGradFriendly;
        survivor.Category ??= loser.Category;
        survivor.FitScore ??= loser.FitScore;
        survivor.Summary ??= loser.Summary;
        survivor.Reasoning ??= loser.Reasoning;

        // Manual work (override, human label) must survive a merge.
        if (survivor.FilterOverride is null && loser.FilterOverride is not null)
        {
            survivor.FilterOverride = loser.FilterOverride;
            survivor.FilterOverrideNote = loser.FilterOverrideNote;
        }
        if (survivor.LabeledAt is null && loser.LabeledAt is not null)
        {
            survivor.HumanIsNewGradFriendly = loser.HumanIsNewGradFriendly;
            survivor.HumanCategory = loser.HumanCategory;
            survivor.LabeledAt = loser.LabeledAt;
        }
    }

    public static string AddSource(string seen, string source)
    {
        var parts = Split(seen).ToList();
        if (!string.IsNullOrWhiteSpace(source) && !parts.Contains(source)) parts.Add(source);
        return string.Join(',', parts);
    }

    private static IEnumerable<string> Split(string seen) =>
        seen.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void FillEmpty(JobPosting target, JobPosting from)
    {
        if (string.IsNullOrWhiteSpace(target.Description)) target.Description = from.Description;
        if (string.IsNullOrWhiteSpace(target.Company)) target.Company = from.Company;
        if (string.IsNullOrWhiteSpace(target.Title)) target.Title = from.Title;
        if (string.IsNullOrWhiteSpace(target.Location)) target.Location = from.Location;
        if (string.IsNullOrWhiteSpace(target.ExternalUrl)) target.ExternalUrl = from.ExternalUrl;

        if (from.PostedAt is { } p && (target.PostedAt is null || p < target.PostedAt)) target.PostedAt = p;
    }
}
