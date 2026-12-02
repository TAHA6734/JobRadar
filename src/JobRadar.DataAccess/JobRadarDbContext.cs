using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;

namespace JobRadar.DataAccess;

public class JobRadarDbContext(DbContextOptions<JobRadarDbContext> options) : DbContext(options)
{
    public DbSet<JobPosting> JobPostings => Set<JobPosting>();
    public DbSet<CollectorRun> CollectorRuns => Set<CollectorRun>();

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
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            e.HasIndex(x => new { x.Source, x.ExternalId }).IsUnique();
        });
        b.Entity<CollectorRun>(e =>
        {
            e.Property(x => x.Source).HasMaxLength(50);
            e.HasIndex(x => new { x.Source, x.RanAt });
        });
    }
}
