using System.Text.RegularExpressions;
using Xunit;

namespace JobRadar.Tests;

/// <summary>Guards for repo-level files: license, start/stop scripts, anonymized fixtures, dashboard text.</summary>
public class RepoFilesTests
{
    private static string RepoFile(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, relative))) return Path.Combine(dir.FullName, relative);
        throw new FileNotFoundException(relative);
    }

    [Fact]
    public void License_is_mit_2026_with_the_owner()
    {
        var text = File.ReadAllText(RepoFile("LICENSE"));
        Assert.StartsWith("MIT License", text);
        Assert.Contains("Copyright (c) 2026 Taha Kayra Tekin", text);
    }

    [Fact]
    public void Start_script_never_echoes_the_secrets_list_and_stop_script_exists()
    {
        var start = File.ReadAllText(RepoFile("start.ps1"));
        Assert.Contains("user-secrets list", start);
        Assert.DoesNotMatch(@"Write-(Host|Output)[^\r\n]*\$line", start);       // loop variable holds every secret line
        Assert.DoesNotMatch(@"Write-(Host|Output)[^\r\n]*\$tokenDir", start);   // path of the token directory
        Assert.Contains("-gt 6", start);
        Assert.True(File.Exists(RepoFile("stop.ps1")));
    }

    [Fact]
    public void Linkedin_fixtures_have_no_query_strings()
    {
        foreach (var name in new[] { "alert_digest", "job_alert", "jobs_email", "saved_jobs" })
        {
            var text = File.ReadAllText(RepoFile($"tests/fixtures/linkedin_{name}_sample.txt"));
            Assert.DoesNotMatch(@"linkedin\.com/[^\s]*\?", text);
            Assert.DoesNotMatch(@"trackingId|otpToken|refId", text);
        }
    }

    [Fact]
    public void Eval_reports_live_in_the_repo_root_docs_folder()
    {
        Assert.NotEmpty(Directory.GetFiles(Path.GetDirectoryName(RepoFile("JobRadar.slnx"))! + "/docs/eval", "eval-*.md"));
        Assert.False(Directory.Exists(Path.Combine(Path.GetDirectoryName(RepoFile("JobRadar.slnx"))!, "src/JobRadar.Worker/docs")));
    }

    [Fact]
    public void Dashboard_warns_about_missing_descriptions_and_formats_small_costs_with_four_decimals()
    {
        var labels = File.ReadAllText(RepoFile("jobradar-web/src/labels.ts"));
        Assert.Contains("açıklama yok, puan güvenilmez", labels);
        Assert.Contains("n.toFixed(n < 1 ? 4 : 2)", labels);
        Assert.Contains("Asistan", File.ReadAllText(RepoFile("jobradar-web/src/components/StatusCard.tsx")));
    }

    [Fact]
    public void Latest_agent_run_answers_204_when_there_is_none_and_the_client_maps_204_to_null()
    {
        Assert.Contains("run is null ? Results.NoContent()", File.ReadAllText(RepoFile("src/JobRadar.API/AgentEndpoints.cs")));
        var api = File.ReadAllText(RepoFile("jobradar-web/src/api.ts"));
        Assert.Contains("orNull && res.status === 204", api);
        Assert.Contains("agent-runs/latest`, undefined, true)", api);
    }
}
