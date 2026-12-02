using JobRadar.Business.Collectors.JSearch;
using JobRadar.Business.Filtering;
using JobRadar.Entity;
using Microsoft.Extensions.Configuration;

namespace JobRadar.Tests;

public class JobFilterTests
{
    // The real Filter section of src/JobRadar.Worker/appsettings.json (copied next to the test dll).
    private static readonly FilterOptions Options = new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "worker-appsettings.json"))
        .Build().GetSection(FilterOptions.Section).Get<FilterOptions>()!;

    private static FilterResult Sample(string employerContains)
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "jsearch_sample.json"));
        var job = JSearchMapper.Map(JSearchMapper.Deserialize(json))
            .Single(j => j.Company!.Contains(employerContains, StringComparison.OrdinalIgnoreCase));
        return JobFilter.Evaluate(job.Title, job.Description, Options);
    }

    [Fact]
    public void Config_is_loaded() => Assert.NotEmpty(Options.TitleBlacklist);

    [Fact]
    public void Migros_3_to_4_years_is_rejected()
    {
        var r = Sample("Migros");
        Assert.Equal(FilterStatus.Rejected, r.Status);
        Assert.Equal("En az 3 yıl deneyim isteniyor", r.Reason);
    }

    [Fact]
    public void Sahibinden_at_least_2_years_is_rejected()
    {
        var r = Sample("sahibinden");
        Assert.Equal(FilterStatus.Rejected, r.Status);
        Assert.Equal("En az 2 yıl deneyim isteniyor", r.Reason);
    }

    [Fact]
    public void Qnb_at_most_1_year_passes() => Assert.Equal(FilterStatus.Passed, Sample("QNB").Status);

    [Fact]
    public void Beko_0_to_2_years_passes() => Assert.Equal(FilterStatus.Passed, Sample("Beko").Status);

    [Fact]
    public void Dream_games_new_grad_passes() => Assert.Equal(FilterStatus.Passed, Sample("Dream Games").Status);

    [Fact]
    public void Canonical_seniority_levels_is_not_senior() => Assert.Equal(FilterStatus.Passed, Sample("Canonical").Status);

    [Theory]
    [InlineData("Senior Backend Developer", "Başlıkta 'Senior' geçiyor")]
    [InlineData("KIDEMLİ Yazılım Geliştirici", "Başlıkta 'KIDEMLİ' geçiyor")]
    [InlineData("Yazılım Mimarı", "Başlıkta 'Mimarı' geçiyor")]
    [InlineData("Engineering Manager", "Başlıkta 'Manager' geçiyor")]
    [InlineData("Sr. Developer", "Başlıkta 'Sr.' geçiyor")]
    [InlineData("Head of Engineering", "Başlıkta 'Head of' geçiyor")]
    [InlineData("Senior Graduate Engineer", "Başlıkta 'Senior' geçiyor")] // whitelist never overrides the blacklist
    public void Blacklisted_titles_are_rejected(string title, string reason)
    {
        var r = JobFilter.Evaluate(title, null, Options);
        Assert.Equal(FilterStatus.Rejected, r.Status);
        Assert.Equal(reason, r.Reason);
    }

    [Fact]
    public void Internship_is_flagged_and_passes()
    {
        var r = JobFilter.Evaluate("Kariyer Deneyim Sürüşü Stajyeri - Bulut ve Haberleşme Servisleri", null, Options);
        Assert.Equal(FilterStatus.Passed, r.Status);
        Assert.True(r.IsInternship);

        Assert.True(JobFilter.Evaluate("Software Engineering Intern", null, Options).IsInternship);
        Assert.False(JobFilter.Evaluate("Internal Tools Developer", null, Options).IsInternship);
    }

    [Fact]
    public void Without_description_only_title_rules_run()
    {
        var r = JobFilter.Evaluate("Backend Developer", null, Options);
        Assert.Equal(FilterStatus.Passed, r.Status);
        Assert.Null(r.Reason);
    }

    [Fact]
    public void Title_whitelist_skips_the_years_rule()
    {
        var r = JobFilter.Evaluate("Junior Developer", "5+ years of experience required", Options);
        Assert.Equal(FilterStatus.Passed, r.Status);
    }

    [Fact]
    public void Description_whitelist_and_zero_range_skip_the_years_rule()
    {
        var text = "Yeni mezun veya 0-2 yıl deneyimli; Python ile en az 3 yıl tercih sebebidir";
        Assert.Equal(FilterStatus.Passed, JobFilter.Evaluate("Backend Developer", text, Options).Status);

        // each one alone is enough
        Assert.Equal(FilterStatus.Passed,
            JobFilter.Evaluate("Backend Developer", "Yeni mezun adaylar. Python ile en az 3 yıl deneyim.", Options).Status);
        Assert.Equal(FilterStatus.Passed,
            JobFilter.Evaluate("Backend Developer", "0–2 yıl deneyimli; Python ile en az 3 yıl deneyim.", Options).Status);
        Assert.Equal(FilterStatus.Passed,
            JobFilter.Evaluate("Backend Developer", "We hire recent graduates. Minimum 4 years of experience in Java.", Options).Status);

        // the title blacklist still applies
        Assert.Equal(FilterStatus.Rejected, JobFilter.Evaluate("Senior Backend Developer", text, Options).Status);

        // without any whitelist the same requirement rejects
        Assert.Equal(FilterStatus.Rejected,
            JobFilter.Evaluate("Backend Developer", "Python ile en az 3 yıl deneyim.", Options).Status);
    }
}
