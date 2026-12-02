using JobRadar.Business.Collectors.JSearch;
using JobRadar.Business.Dedup;
using JobRadar.Business.Filtering;
using JobRadar.Entity;

namespace JobRadar.Tests;

public class CanonicalKeyTests
{
    [Fact]
    public void Email_uses_the_linkedin_id() =>
        Assert.Equal("li:4326350986", CanonicalKey.For("LinkedInEmail", "4326350986", "https://www.linkedin.com/jobs/view/4326350986"));

    [Fact]
    public void JSearch_linkedin_slug_urls_map_to_the_same_key_as_the_email()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "jsearch_sample.json"));
        var jobs = JSearchMapper.Map(JSearchMapper.Deserialize(json));

        var dream = jobs.Single(j => j.Company == "Dream Games");
        Assert.Contains("linkedin.com", dream.ExternalUrl);
        Assert.Equal("li:3976007336", CanonicalKey.For(dream.Source, dream.ExternalId, dream.ExternalUrl));
        Assert.Equal(CanonicalKey.For("LinkedInEmail", "3976007336", null),
            CanonicalKey.For(dream.Source, dream.ExternalId, dream.ExternalUrl));
    }

    [Theory]
    [InlineData("https://www.linkedin.com/comm/jobs/view/4326350986/?trackingId=x", "li:4326350986")]
    [InlineData("https://tr.linkedin.com/jobs/view/some-title-at-acme-123456789?refId=1", "li:123456789")]
    [InlineData("https://careers.acme.com/jobs/view/123456789", "js:UID1")]
    [InlineData("https://tr.linkedin.com/jobs/collections/recommended", "js:UID1")]
    [InlineData("", "js:UID1")]
    public void JSearch_keys(string url, string expected) =>
        Assert.Equal(expected, CanonicalKey.For("JSearch", "UID1", url));
}

public class JobMergerTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private static JobPosting Row(string source, string? description = null, string? company = null, DateTime? posted = null) => new()
    {
        Source = source, ExternalId = "1", ExternalUrl = "https://www.linkedin.com/jobs/view/1", Title = "T", Location = "L",
        Description = description, Company = company, PostedAt = posted, SeenInSources = source,
        FirstSeenAt = T0, LastSeenAt = T0,
    };

    [Fact]
    public void Fills_empty_fields_but_never_overwrites_filled_ones()
    {
        var existing = Row("LinkedInEmail", company: "Acme");
        var incoming = Row("JSearch", description: "desc", company: "Other");
        incoming.Title = "Other title";

        JobMerger.Enrich(existing, incoming, "JSearch", T0.AddDays(1));

        Assert.Equal("desc", existing.Description);
        Assert.Equal("Acme", existing.Company);
        Assert.Equal("T", existing.Title);
        Assert.Equal("LinkedInEmail,JSearch", existing.SeenInSources);
        Assert.Equal(T0.AddDays(1), existing.LastSeenAt);
        Assert.Equal(T0, existing.FirstSeenAt);

        var again = Row("JSearch", description: "new desc");
        JobMerger.Enrich(existing, again, "JSearch", T0.AddDays(2));
        Assert.Equal("desc", existing.Description);
        Assert.Equal("LinkedInEmail,JSearch", existing.SeenInSources); // no duplicate source
    }

    [Fact]
    public void Posted_at_keeps_the_oldest()
    {
        var existing = Row("LinkedInEmail", posted: T0); // email date
        JobMerger.Enrich(existing, Row("JSearch", posted: T0.AddDays(-3)), "JSearch", T0);
        Assert.Equal(T0.AddDays(-3), existing.PostedAt);

        JobMerger.Enrich(existing, Row("JSearch", posted: T0), "JSearch", T0);
        Assert.Equal(T0.AddDays(-3), existing.PostedAt);

        var empty = Row("LinkedInEmail");
        JobMerger.Enrich(empty, Row("JSearch", posted: T0), "JSearch", T0);
        Assert.Equal(T0, empty.PostedAt);
    }

    [Fact]
    public void Merging_a_duplicate_keeps_progress_and_unions_sources()
    {
        var survivor = Row("JSearch", description: "d");
        var loser = Row("LinkedInEmail");
        loser.Status = JobStatus.Ilgileniyorum;
        loser.FirstSeenAt = T0.AddDays(-2);
        loser.LastSeenAt = T0.AddDays(2);

        JobMerger.MergeDuplicate(survivor, loser);

        Assert.Equal(JobStatus.Ilgileniyorum, survivor.Status);
        Assert.Equal("JSearch,LinkedInEmail", survivor.SeenInSources);
        Assert.Equal(T0.AddDays(-2), survivor.FirstSeenAt);
        Assert.Equal(T0.AddDays(2), survivor.LastSeenAt);
        Assert.Equal("d", survivor.Description);
    }
}

public class ExperienceParserTests
{
    [Theory]
    [InlineData("20 yıldır Türkiye'nin en beğenilen şirketi", null)]
    [InlineData("2017 yılında AR-GE merkezi olarak onaylanan", null)]
    [InlineData("3 yılını dolduran çalışanlara hediye, deneyim paylaşımı", null)]
    [InlineData("Experience with a budget of USD 2,000 per year", null)]
    [InlineData("20 years of warranty on all products", null)]
    [InlineData("Yeni mezun veya en fazla 1 yıl iş deneyimine sahip olmak", null)]
    [InlineData("En az 2 yıl deneyim sahibi", 2)]
    [InlineData("Java ile 3-4 yıl profesyonel yazılım geliştirme konusunda deneyimli", 3)]
    [InlineData("minimum 3 years of experience", 3)]
    [InlineData("5+ years experience", 5)]
    [InlineData("3 yıllık deneyim", 3)]
    public void Extracts_minimum_years(string text, int? expected) =>
        Assert.Equal(expected, ExperienceParser.Parse(text).MinYears);

    [Theory]
    [InlineData("0-2 yıl deneyim", true)]
    [InlineData("candidates with 0–2 years of experience", true)]
    [InlineData("1-2 years of experience", false)]
    public void Detects_zero_lower_bound(string text, bool expected) =>
        Assert.Equal(expected, ExperienceParser.Parse(text).HasZeroLowerBound);
}
