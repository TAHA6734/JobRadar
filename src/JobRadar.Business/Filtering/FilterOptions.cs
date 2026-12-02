namespace JobRadar.Business.Filtering;

/// <summary>
/// Bound from the "Filter" section of appsettings.json (no rules live in code).
/// A term is matched on word boundaries; a trailing '*' lets it take Turkish suffixes ("mimar*" → "Mimarı").
/// </summary>
public class FilterOptions
{
    public const string Section = "Filter";

    public int MinYearsToReject { get; set; } = 2;

    /// <summary>Title contains one of these → Rejected.</summary>
    public List<string> TitleBlacklist { get; set; } = [];

    /// <summary>Title contains one of these → the years-of-experience rule is skipped (blacklist still applies).</summary>
    public List<string> TitleWhitelist { get; set; } = [];

    /// <summary>Description contains one of these → the years-of-experience rule is skipped (title blacklist still applies).</summary>
    public List<string> DescriptionWhitelistTerms { get; set; } = [];

    /// <summary>Title contains one of these → IsInternship (never rejects by itself).</summary>
    public List<string> InternshipTerms { get; set; } = [];
}
