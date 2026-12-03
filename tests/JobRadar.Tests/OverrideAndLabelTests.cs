using JobRadar.Business.Dedup;
using JobRadar.Business.Filtering;
using JobRadar.Business.Services;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobRadar.Tests;

public class OverrideAndLabelTests
{
    private static readonly FilterOptions Options = new() { TitleBlacklist = ["senior"], MinYearsToReject = 2 };

    private static JobPosting Job(string id, string title = "Senior Developer") => new()
    {
        Source = "JSearch", ExternalId = id, ExternalUrl = "https://x.com/" + id, Title = title, Location = "Istanbul",
        CollectedAt = DateTime.UtcNow, FirstSeenAt = DateTime.UtcNow, LastSeenAt = DateTime.UtcNow, SeenInSources = "JSearch",
    };

    [Fact]
    public void Filter_apply_never_touches_override_or_label()
    {
        var j = Job("1");
        j.FilterOverride = FilterStatus.Passed; j.FilterOverrideNote = "ok";
        j.HumanIsNewGradFriendly = true; j.HumanCategory = "Backend/.NET"; j.LabeledAt = DateTime.UtcNow;

        JobFilter.Apply(j, Options);

        Assert.Equal(FilterStatus.Rejected, j.FilterStatus);
        Assert.Equal(FilterStatus.Passed, j.FilterOverride);
        Assert.Equal("ok", j.FilterOverrideNote);
        Assert.Equal("Backend/.NET", j.HumanCategory);
        Assert.NotNull(j.LabeledAt);
    }

    [Fact]
    public void Merge_carries_override_and_label_from_the_loser()
    {
        var survivor = Job("1");
        var loser = Job("2");
        loser.FilterOverride = FilterStatus.Rejected; loser.FilterOverrideNote = "n";
        loser.HumanIsNewGradFriendly = false; loser.HumanCategory = "Game"; loser.LabeledAt = DateTime.UtcNow;

        JobMerger.MergeDuplicate(survivor, loser);

        Assert.Equal(FilterStatus.Rejected, survivor.FilterOverride);
        Assert.Equal("n", survivor.FilterOverrideNote);
        Assert.Equal("Game", survivor.HumanCategory);
        Assert.False(survivor.HumanIsNewGradFriendly);
    }

    [Fact]
    public async Task Reprocess_keeps_override_and_label_and_recomputes_the_rule_status()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opts = new DbContextOptionsBuilder<JobRadarDbContext>().UseSqlite(conn).Options;

        await using (var seed = new JobRadarDbContext(opts))
        {
            await seed.Database.EnsureCreatedAsync();
            var overridden = Job("1");
            overridden.FilterOverride = FilterStatus.Passed; overridden.FilterOverrideNote = "elle";
            overridden.HumanIsNewGradFriendly = true; overridden.HumanCategory = "Backend/.NET"; overridden.LabeledAt = DateTime.UtcNow;
            var plain = Job("2", "Junior Developer");
            seed.JobPostings.AddRange(overridden, plain);
            await seed.SaveChangesAsync();
        }

        await using (var db = new JobRadarDbContext(opts))
            await new JobReprocessService(db, Microsoft.Extensions.Options.Options.Create(Options)).RunAsync(false, CancellationToken.None);

        await using var check = new JobRadarDbContext(opts);
        var j = await check.JobPostings.SingleAsync(x => x.ExternalId == "1");
        Assert.Equal(FilterStatus.Rejected, j.FilterStatus);      // rule re-applied
        Assert.Equal(FilterStatus.Passed, j.FilterOverride);      // override untouched
        Assert.Equal("elle", j.FilterOverrideNote);
        Assert.Equal("Backend/.NET", j.HumanCategory);
        Assert.True(j.HumanIsNewGradFriendly);
        Assert.NotNull(j.LabeledAt);
        Assert.Equal(FilterStatus.Passed, (await check.JobPostings.SingleAsync(x => x.ExternalId == "2")).FilterStatus);
    }
}
