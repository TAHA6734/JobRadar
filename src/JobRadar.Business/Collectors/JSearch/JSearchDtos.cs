namespace JobRadar.Business.Collectors.JSearch;

// Property names map to JSearch's snake_case JSON via JsonNamingPolicy.SnakeCaseLower.
public class JSearchResponse
{
    public JSearchData? Data { get; set; }
}

public class JSearchData
{
    public List<JSearchJob>? Jobs { get; set; }
}

public class JSearchJob
{
    public string? JobUid { get; set; }
    public string? JobId { get; set; }
    public string? JobTitle { get; set; }
    public string? EmployerName { get; set; }
    public string? JobLocation { get; set; }
    public string? JobApplyLink { get; set; }
    public string? JobGoogleLink { get; set; }
    public string? JobDescription { get; set; }
    public string? JobPostedAtDatetimeUtc { get; set; }
}
