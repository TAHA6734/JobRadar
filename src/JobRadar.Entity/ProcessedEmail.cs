namespace JobRadar.Entity;

public class ProcessedEmail
{
    public int Id { get; set; }
    public required string MessageId { get; set; }
    public required string Source { get; set; }
    public DateTime ProcessedAt { get; set; }
    public int JobsFound { get; set; }
}
