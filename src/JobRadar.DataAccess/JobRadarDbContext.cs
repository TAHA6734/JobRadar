using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;

namespace JobRadar.DataAccess;

public class JobRadarDbContext(DbContextOptions<JobRadarDbContext> options) : DbContext(options)
{
    public DbSet<JobPosting> JobPostings => Set<JobPosting>();
    public DbSet<CollectorRun> CollectorRuns => Set<CollectorRun>();
    public DbSet<ProcessedEmail> ProcessedEmails => Set<ProcessedEmail>();
    public DbSet<JobClassification> JobClassifications => Set<JobClassification>();
    public DbSet<LlmCall> LlmCalls => Set<LlmCall>();
    public DbSet<AgentRun> AgentRuns => Set<AgentRun>();
    public DbSet<AgentStep> AgentSteps => Set<AgentStep>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<JobPosting>(e =>
        {
            e.Property(x => x.Source).HasMaxLength(50);
            e.Property(x => x.ExternalId).HasMaxLength(200);
            e.Property(x => x.ExternalUrl).HasMaxLength(2000);
            e.Property(x => x.Title).HasMaxLength(500);
            e.Property(x => x.Company).HasMaxLength(300);
            e.Property(x => x.Location).HasMaxLength(300);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            e.HasIndex(x => new { x.Source, x.ExternalId }).IsUnique();
            e.Property(x => x.CanonicalKey).HasMaxLength(100);
            // Filtered: rows not yet backfilled (NULL key) never collide; see JobReprocessService.
            e.HasIndex(x => x.CanonicalKey).IsUnique().HasFilter("[CanonicalKey] IS NOT NULL");
            e.Property(x => x.SeenInSources).HasMaxLength(200);
            e.Property(x => x.FilterStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.FilterReason).HasMaxLength(300);
            e.Property(x => x.FilterOverride).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.FilterOverrideNote).HasMaxLength(500);
            e.Property(x => x.HumanCategory).HasMaxLength(50);
        });
        b.Entity<JobClassification>(e =>
        {
            e.Property(x => x.Model).HasMaxLength(100);
            e.Property(x => x.PromptVersion).HasMaxLength(50);
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Confidence).HasMaxLength(10);
            e.Property(x => x.Summary).HasMaxLength(1000);
            e.Property(x => x.Reasoning).HasMaxLength(2000);
            // InputHadDescription is part of the key: when a description arrives later, the new verdict is added and the old one stays as history.
            e.HasIndex(x => new { x.JobId, x.Model, x.PromptVersion, x.InputHadDescription }).IsUnique();
            e.HasOne<JobPosting>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<LlmCall>(e =>
        {
            e.Property(x => x.Model).HasMaxLength(100);
            e.Property(x => x.PromptVersion).HasMaxLength(50);
            e.Property(x => x.Error).HasMaxLength(1000);
            e.Property(x => x.EstimatedCostUsd).HasPrecision(18, 8);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.JobId, x.Model, x.PromptVersion });
        });
        b.Entity<AgentRun>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Model).HasMaxLength(100);
            e.Property(x => x.PromptVersion).HasMaxLength(50);
            e.Property(x => x.Error).HasMaxLength(1000);
            e.Property(x => x.EstimatedCostUsd).HasPrecision(18, 8);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasIndex(x => x.JobId);
            e.HasOne<JobPosting>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<AgentStep>(e =>
        {
            e.Property(x => x.ToolName).HasMaxLength(50);
            // nvarchar(max): the runner keeps the full invalid save_report draft (<= 20K chars) for inspection.
            e.Property(x => x.ResultSummary).HasMaxLength(600);
            e.HasIndex(x => new { x.RunId, x.Index });
            e.HasOne<AgentRun>().WithMany().HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<ProcessedEmail>(e =>
        {
            e.Property(x => x.MessageId).HasMaxLength(100);
            e.Property(x => x.Source).HasMaxLength(50);
            e.HasIndex(x => x.MessageId).IsUnique();
        });
        b.Entity<CollectorRun>(e =>
        {
            e.Property(x => x.Source).HasMaxLength(50);
            e.HasIndex(x => new { x.Source, x.RanAt });
        });
    }
}
