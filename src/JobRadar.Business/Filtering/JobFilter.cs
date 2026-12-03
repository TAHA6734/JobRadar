using JobRadar.Entity;

namespace JobRadar.Business.Filtering;

public record FilterResult(FilterStatus Status, string? Reason, bool IsInternship);

public static class JobFilter
{
    /// <summary>
    /// 1. Title blacklist → Rejected (always applies).
    /// 2. No description → only title rules ran → Passed.
    /// 3. Title or description whitelist, or a "0-N years" range → years rule skipped → Passed.
    /// 4. Largest minimum years &gt;= MinYearsToReject → Rejected.
    /// Internship (title terms) is only a flag; it never rejects.
    /// </summary>
    public static FilterResult Evaluate(string title, string? description, FilterOptions o)
    {
        var foldedTitle = TextFold.Fold(title);
        var internship = TextFold.FindTerm(foldedTitle, o.InternshipTerms) is not null;

        if (TextFold.FindTerm(foldedTitle, o.TitleBlacklist) is { } hit)
            return new(FilterStatus.Rejected, $"Başlıkta '{title.Substring(hit.Start, hit.Length)}' geçiyor", internship);

        if (string.IsNullOrWhiteSpace(description)) return new(FilterStatus.Passed, null, internship);
        if (TextFold.FindTerm(foldedTitle, o.TitleWhitelist) is not null) return new(FilterStatus.Passed, null, internship);
        if (TextFold.FindTerm(TextFold.Fold(description), o.DescriptionWhitelistTerms) is not null)
            return new(FilterStatus.Passed, null, internship);

        var exp = ExperienceParser.Parse(description);
        if (exp.HasZeroLowerBound) return new(FilterStatus.Passed, null, internship);
        if (exp.MinYears is { } years && years >= o.MinYearsToReject)
            return new(FilterStatus.Rejected, $"En az {years} yıl deneyim isteniyor", internship);

        return new(FilterStatus.Passed, null, internship);
    }

    /// <summary>Evaluates and writes the result onto the posting. Never touches FilterOverride or the human label.</summary>
    public static void Apply(JobPosting job, FilterOptions o)
    {
        var r = Evaluate(job.Title, job.Description, o);
        job.FilterStatus = r.Status;
        job.FilterReason = r.Reason;
        job.IsInternship = r.IsInternship;
    }
}
