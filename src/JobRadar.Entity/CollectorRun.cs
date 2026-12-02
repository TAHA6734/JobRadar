namespace JobRadar.Entity;

public class CollectorRun
{
    public int Id { get; set; }
    public required string Source { get; set; }
    public DateTime RanAt { get; set; }
    public int RequestCount { get; set; }
    public int Fetched { get; set; }
    public int Inserted { get; set; }
    public string? Error { get; set; }
}
