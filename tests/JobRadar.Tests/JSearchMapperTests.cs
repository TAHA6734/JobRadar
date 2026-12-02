using JobRadar.Business.Collectors.JSearch;
using JobRadar.Entity;

namespace JobRadar.Tests;

public class JSearchMapperTests
{
    private static JSearchResponse LoadSample() =>
        JSearchMapper.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "jsearch_sample.json")))!;

    [Fact]
    public void Builds_search_v2_url_from_options()
    {
        var o = new JSearchOptions { Country = "tr", DatePosted = "3days" };
        Assert.Equal("search-v2?query=junior%20dev%20in%20Turkey&num_pages=1&country=tr&date_posted=3days",
            JSearchCollector.BuildUrl(o, "junior dev in Turkey"));
        o.SearchPath = "/other";
        Assert.StartsWith("other?", JSearchCollector.BuildUrl(o, "x"));
    }

    [Fact]
    public void Maps_all_sample_jobs_with_unique_ids()
    {
        var sample = LoadSample();
        var jobs = JSearchMapper.Map(sample);

        Assert.Equal(sample.Data!.Jobs!.Count, jobs.Count);
        Assert.All(jobs, j => Assert.False(string.IsNullOrWhiteSpace(j.ExternalId)));
        Assert.Equal(jobs.Count, jobs.Select(j => j.ExternalId).Distinct().Count());
    }

    [Fact]
    public void Maps_first_job_fields()
    {
        var sample = LoadSample();
        var raw = sample.Data!.Jobs![0];
        var job = JSearchMapper.Map(sample)[0];

        Assert.Equal("JSearch", job.Source);
        Assert.Equal(raw.JobUid, job.ExternalId);
        Assert.Equal("Istanbul, Türkiye", job.Location); // from job_location, not job_country ("US")
        Assert.Equal("Software Engineer (New Grad)", job.Title);
        Assert.Equal("Dream Games", job.Company);
        Assert.Equal(raw.JobApplyLink, job.ExternalUrl);
        Assert.Equal(new DateTime(2026, 11, 30, 17, 0, 0, DateTimeKind.Utc), job.PostedAt);
        Assert.Equal(JobStatus.Yeni, job.Status);
        Assert.Null(job.FitScore);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Falls_back_to_job_id_when_job_uid_is_empty(string? uid)
    {
        var sample = LoadSample();
        var raw = sample.Data!.Jobs![0];
        raw.JobUid = uid;

        var job = JSearchMapper.Map(sample)[0];

        Assert.Equal(raw.JobId, job.ExternalId);
    }

    [Fact]
    public void Skips_jobs_without_any_id_and_tolerates_missing_optional_fields()
    {
        var response = new JSearchResponse
        {
            Data = new() { Jobs = [new() { JobTitle = "No id" }, new() { JobUid = "x", JobTitle = "Ok" }] }
        };

        var jobs = JSearchMapper.Map(response);

        var job = Assert.Single(jobs);
        Assert.Equal("x", job.ExternalId);
        Assert.Null(job.Company);
        Assert.Null(job.Description);
        Assert.Null(job.PostedAt);
    }
}
