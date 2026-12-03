using JobRadar.Business.Collectors.LinkedInEmail;

namespace JobRadar.Tests;

public class LinkedInEmailParserTests
{
    private static readonly DateTime MailDate = new(2026, 12, 1, 9, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void Parses_real_sample_email()
    {
        var text = ReadFixture("linkedin_jobs_email_sample.txt");

        var jobs = LinkedInEmailParser.Parse(text, MailDate);

        var job = Assert.Single(jobs);
        Assert.Equal("4326350986", job.ExternalId);
        Assert.Equal("Maya Okulları", job.Company);
        Assert.Contains("Greater Antalya", job.Location);
        Assert.DoesNotContain(jobs, j => j.ExternalId == "4474612848"); // reference job in the first line
        Assert.Equal("https://www.linkedin.com/jobs/view/4326350986", job.ExternalUrl);
        Assert.DoesNotContain('?', job.ExternalUrl);
        Assert.Equal("LinkedInEmail", job.Source);
        Assert.Null(job.Description);
        Assert.Equal(MailDate, job.PostedAt);
    }

    private static string ReadFixture(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "fixtures", name);
        Assert.True(File.Exists(path), $"tests/fixtures/{name} is missing");
        var text = File.ReadAllText(path);
        Assert.False(string.IsNullOrWhiteSpace(text), $"tests/fixtures/{name} is empty");
        return text;
    }

    [Fact]
    public void Parses_digest_sample_without_blank_lines()
    {
        var job = Assert.Single(LinkedInEmailParser.Parse(ReadFixture("linkedin_alert_digest_sample.txt"), MailDate));
        Assert.Equal("4494895312", job.ExternalId);
        Assert.Equal("Yazılım Geliştirme Stajyeri", job.Title);
        Assert.Equal("Medaxxa Medikal", job.Company);
        Assert.Equal("İstanbul, Türkiye", job.Location);
    }

    [Fact]
    public void Parses_job_alert_sample()
    {
        var jobs = LinkedInEmailParser.Parse(ReadFixture("linkedin_job_alert_sample.txt"), MailDate);

        Assert.Equal(["4494299840", "4494840956", "4485071410"], jobs.Select(j => j.ExternalId));
        Assert.Equal("AI Engineer, Performance Marketing", jobs[0].Title);
        Assert.Equal("Dream Games", jobs[0].Company);
        Assert.Equal("İstanbul, Türkiye", jobs[0].Location);
        Assert.Equal("QNB Türkiye", jobs[1].Company);
        Assert.Equal("AI Engineer", jobs[2].Title);
        Assert.Equal("Vertigo Games", jobs[2].Company);
        Assert.All(jobs, j => Assert.DoesNotContain('?', j.ExternalUrl));
    }

    [Fact]
    public void Parses_saved_jobs_sample_and_counts_a_twice_linked_job_once()
    {
        var jobs = LinkedInEmailParser.Parse(ReadFixture("linkedin_saved_jobs_sample.txt"), MailDate);

        Assert.Equal(["4488288554", "4488282552", "4349731904"], jobs.Select(j => j.ExternalId));
        Assert.Equal("Kariyer Deneyim Sürüşü Stajyeri - Bulut ve Haberleşme Servisleri", jobs[0].Title);
        Assert.Equal("Eczacıbaşı Bilişim", jobs[0].Company);
        Assert.Equal("Türk Telekom Genç Mühendis 2026", jobs[1].Title);
        Assert.Equal("Türk Telekom", jobs[1].Company);
        Assert.Equal("Bilgisayar Mühendisi", jobs[2].Title);
        Assert.Equal("Aselsan", jobs[2].Company);
        Assert.Equal("Ankara, Türkiye", jobs[2].Location);
    }

    // Real format: card = 3 lines without blank lines (an intro sentence may sit right above it),
    // then a blank line and a variable number of extra lines, then the marker.
    private const string TwoJobs = """
        Your job alert for junior developer https://www.linkedin.com/comm/jobs/search?trackingId=abc
        Similar to https://www.linkedin.com/comm/jobs/view/9999999999?trackingId=abc

        ---------------------------------------------------------

        Junior .NET Developer
        Acme Yazılım
        Istanbul, Türkiye

        Bu şirket aktif olarak işe alım yapıyor
        1 okul mezunu
        İş ilanını görüntüleyin: https://www.linkedin.com/comm/jobs/view/1111111111?trackingId=xyz&refId=1

        ---------------------------------------------------------

        Bu sana uygun bir ilan olabilir
        Software Engineer (New Grad)
        Globex
        Ankara, Türkiye

        Kolay Başvuru

        View job:
        https://www.linkedin.com/comm/jobs/view/2222222222?trackingId=q

        ---------------------------------------------------------
        """;

    [Fact]
    public void Parses_two_jobs_in_real_format_with_variable_extra_lines()
    {
        var jobs = LinkedInEmailParser.Parse(TwoJobs, MailDate);

        Assert.Equal(2, jobs.Count);

        Assert.Equal("1111111111", jobs[0].ExternalId);
        Assert.Equal("Junior .NET Developer", jobs[0].Title);
        Assert.Equal("Acme Yazılım", jobs[0].Company);
        Assert.Equal("Istanbul, Türkiye", jobs[0].Location);

        Assert.Equal("2222222222", jobs[1].ExternalId); // link on the line after "View job:"
        Assert.Equal("Software Engineer (New Grad)", jobs[1].Title); // intro sentence above the card is skipped
        Assert.Equal("Globex", jobs[1].Company);
        Assert.Equal("Ankara, Türkiye", jobs[1].Location);

        Assert.DoesNotContain(jobs, j => j.ExternalId == "9999999999");
        Assert.All(jobs, j => Assert.DoesNotContain('?', j.ExternalUrl));
    }

    [Fact]
    public void Does_not_look_past_the_previous_marker_without_separator()
    {
        // Job B has no card of its own; it must not borrow Job A's lines.
        var text = """
            Job A
            Company A
            Loc A

            View job: https://www.linkedin.com/jobs/view/1?t=1
            Only two
            lines

            View job: https://www.linkedin.com/jobs/view/2?t=2
            """;

        var jobs = LinkedInEmailParser.Parse(text, MailDate);

        Assert.Equal(["1"], jobs.Select(j => j.ExternalId));
    }

    [Fact]
    public void Same_job_twice_in_one_mail_is_returned_once()
    {
        var block = "T\nC\nL\nView job: https://www.linkedin.com/jobs/view/5?x=1\n---\n";
        Assert.Single(LinkedInEmailParser.Parse(block + block, MailDate));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Thanks for confirming your alert.\nSee https://www.linkedin.com/jobs/view/123?x=1")]
    public void Mail_without_job_blocks_yields_no_jobs(string text) =>
        Assert.Empty(LinkedInEmailParser.Parse(text, MailDate));
}
