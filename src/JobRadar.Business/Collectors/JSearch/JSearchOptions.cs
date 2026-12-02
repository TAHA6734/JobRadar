namespace JobRadar.Business.Collectors.JSearch;

public class JSearchOptions
{
    public const string Section = "JSearch";

    /// <summary>Hard cap per run: the free tier is 200 requests/month.</summary>
    public const int MaxQueriesPerRun = 6;

    /// <summary>The worker stops calling once the monthly request total exceeds this.</summary>
    public const int MonthlyRequestLimit = 190;

    public string ApiKey { get; set; } = "";
    public string BaseUrl { get; set; } = "https://jsearch.p.rapidapi.com/";
    public string SearchPath { get; set; } = "search-v2";
    public string DatePosted { get; set; } = "3days";
    public string Country { get; set; } = "tr";
    public List<string> Queries { get; set; } = [];
}
