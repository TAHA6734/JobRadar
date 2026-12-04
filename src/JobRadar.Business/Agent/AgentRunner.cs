using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JobRadar.Business.Filtering;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobRadar.Business.Agent;

/// <summary>
/// The tool-use loop of the Application Assistant. It only reads (job, CV, web) and saves a report; there is no tool that sends anything.
/// Limits: MaxSteps model turns, MaxRunSeconds wall clock, Agent:MonthlyBudgetUsd checked before every step.
/// </summary>
public partial class AgentRunner(JobRadarDbContext db, IAgentModel model, IWebSearcher searcher, IOptions<AgentOptions> options, ILogger<AgentRunner> log)
{
    private AgentOptions O => options.Value;

    public static readonly IReadOnlyList<AgentToolDef> Tools =
    [
        new("get_job_detail", "Read the job posting (title, company, location, description) and its stored classification.",
            """{"type":"object","properties":{"jobId":{"type":"integer"}},"required":["jobId"]}"""),
        new("read_cv", "Read the candidate's CV (markdown). No arguments.", """{"type":"object","properties":{}}"""),
        new("search_company", "Web search about the hiring company. The query must contain ONLY company/posting information: never the candidate's name or anything from the CV. Max 3 uses.",
            """{"type":"object","properties":{"query":{"type":"string"}},"required":["query"]}"""),
        new("save_report", "Save the analysis report: strengths, gaps, interviewQuestions, companyBrief, fitSummary. NO cover letter here. Call it once, before save_cover_letter. It does not end the run.", AgentReport.Schema, Strict: true),
        new("save_cover_letter", "Save the cover letter draft (the single field coverLetterDraft, letter text only). Only after save_report succeeded. This ends the run.", AgentReport.CoverLetterSchema, Strict: true),
    ];

    [GeneratedRegex(@"<\s*/?\s*(job_posting|web_results|candidate_cv)[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"^agent\.(v\d+)\.md$", RegexOptions.IgnoreCase)]
    private static partial Regex FileNameRegex();

    public static string Clean(string s) => TagRegex().Replace(s, "[tag removed]");

    public static DateTime StartOfMonth(DateTime utcNow) => new(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>Month-to-date agent spend. Summed client-side: SQLite (tests) cannot aggregate decimals.</summary>
    public static async Task<decimal> MonthToDateSpendAsync(JobRadarDbContext db, DateTime utcNow, CancellationToken ct)
    {
        var start = StartOfMonth(utcNow);
        return (await db.AgentRuns.Where(r => r.CreatedAt >= start).Select(r => r.EstimatedCostUsd).ToListAsync(ct)).Sum();
    }

    /// <summary>Atomic Pending → Running; false when another worker (or a retry) already took it.</summary>
    public static async Task<bool> TryClaimAsync(JobRadarDbContext db, int runId, CancellationToken ct) =>
        await db.AgentRuns.Where(r => r.Id == runId && r.Status == AgentRunStatus.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, AgentRunStatus.Running).SetProperty(r => r.StartedAt, DateTime.UtcNow), ct) == 1;

    /// <summary>Runs left in Running after a crash/restart can never finish; mark them Failed.</summary>
    public static async Task<int> FailStaleAsync(JobRadarDbContext db, int maxRunSeconds, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-2 * maxRunSeconds);
        return await db.AgentRuns.Where(r => r.Status == AgentRunStatus.Running && r.StartedAt < cutoff)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, AgentRunStatus.Failed)
                .SetProperty(r => r.Error, "Worker yeniden başladı veya yanıt vermedi.").SetProperty(r => r.FinishedAt, DateTime.UtcNow), ct);
    }

    public string PromptVersion
    {
        get
        {
            var m = FileNameRegex().Match(O.PromptFile);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant()
                : throw new InvalidOperationException($"Agent:PromptFile '{O.PromptFile}' must look like agent.v1.md");
        }
    }

    private decimal Cost(int inTok, int outTok, int searches = 0) =>
        (inTok * O.InputPricePerMTok + outTok * O.OutputPricePerMTok) / 1_000_000m + searches * O.WebSearchPricePerRequest;

    // Per-run state; RunAsync resets it (the runner is scoped and the worker may reuse it).
    private string? _cv;
    private bool _cvLoaded;
    private readonly Dictionary<string, int> _invalid = []; // failed attempts per save tool: each tool has its own limit
    private AgentReport? _report;                            // saved by save_report, completed by save_cover_letter
    private readonly List<WebSource> _sources = [];

    private string? LoadCv()
    {
        if (_cvLoaded) return _cv;
        _cvLoaded = true;
        if (!string.IsNullOrWhiteSpace(O.CvPath) && File.Exists(O.CvPath)) _cv = File.ReadAllText(O.CvPath);
        return _cv;
    }

    /// <summary>Name tokens (>= 2 chars) that must never appear in a search query.</summary>
    internal IEnumerable<string> CandidateNameTokens()
    {
        var name = O.CandidateName;
        if (string.IsNullOrWhiteSpace(name) && LoadCv() is { } cv)
            name = cv.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("# ") && !l.StartsWith("## "))?[2..] ?? "";
        return name.Split([' ', '\t', ',', '-'], StringSplitOptions.RemoveEmptyEntries).Where(t => t.Length >= 2);
    }

    public async Task<AgentRun> RunAsync(int runId, CancellationToken ct, string? systemTemplate = null)
    {
        (_cv, _cvLoaded, _report) = (null, false, null);
        _invalid.Clear();
        _sources.Clear();
        var run = await db.AgentRuns.FirstAsync(r => r.Id == runId, ct);
        var job = await db.JobPostings.FirstOrDefaultAsync(j => j.Id == run.JobId, ct);
        run.Status = AgentRunStatus.Running;
        run.StartedAt ??= DateTime.UtcNow;
        run.Model = O.Model;
        if (job is null) return await FailAsync(run, "İlan bulunamadı.", ct);
        run.PromptVersion = PromptVersion;
        await db.SaveChangesAsync(ct);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(O.MaxRunSeconds));
        try
        {
            return await LoopAsync(run, job, systemTemplate ?? File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "prompts", O.PromptFile)), cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return await FailAsync(run, $"Süre sınırı aşıldı ({O.MaxRunSeconds} sn).", CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
            await FailAsync(run, "İptal edildi.", CancellationToken.None);
            throw;
        }
        catch (Exception e)
        {
            log.LogError(e, "Agent run {RunId} failed", runId);
            return await FailAsync(run, "Agent hatası: " + Trim(e.Message, 300), CancellationToken.None);
        }
    }

    private async Task<AgentRun> LoopAsync(AgentRun run, JobPosting job, string system, CancellationToken ct)
    {
        var session = model.Start(system,
            $"Prepare the application report for job #{job.Id}. Start with get_job_detail, then read_cv, then search_company, then save_report, then save_cover_letter.",
            Tools, O.MaxOutputTokens);
        IReadOnlyList<ToolResult> results = [];
        string? note = null;
        var nudged = false;
        var jobText = job.Title + "\n" + job.Description;

        for (var step = 1; ; step++)
        {
            if (step > O.MaxSteps) return await FailAsync(run, $"Adım sınırı aşıldı ({O.MaxSteps}); rapor kaydedilmedi.", ct);
            var spent = await MonthToDateSpendAsync(db, DateTime.UtcNow, ct);
            if (spent >= O.MonthlyBudgetUsd)
                return await FailAsync(run, $"Aylık agent bütçesi doldu (${spent:F2} / ${O.MonthlyBudgetUsd:F2}).", ct);

            var r = await session.StepAsync(results, note, ct);
            note = null;
            run.StepCount = step;
            await RecordTurnAsync(run, step, r, ct);

            if (r.StopReason == "max_tokens")
            {
                // Truncated (thinking + report ate the limit): retry the SAME request once with a higher limit; a second cut fails the run.
                var retryLimit = O.RetryOutputTokens;
                db.AgentSteps.Add(new AgentStep
                {
                    RunId = run.Id, Index = step, ToolName = "model_turn", IsError = true, CreatedAt = DateTime.UtcNow,
                    InputTokens = r.InputTokens, OutputTokens = r.OutputTokens,
                    ResultSummary = $"max_tokens ({r.OutputTokens} çıktı token); {retryLimit} sınırıyla yeniden deneniyor",
                });
                await db.SaveChangesAsync(ct);
                if (await MonthToDateSpendAsync(db, DateTime.UtcNow, ct) >= O.MonthlyBudgetUsd)
                    return await FailAsync(run, "Aylık agent bütçesi doldu; kesilen adım yeniden denenemedi.", ct);
                r = await session.RetryAsync(retryLimit, ct);
                await RecordTurnAsync(run, step, r, ct, retry: true);
            }

            if (r.StopReason == "refusal") return await FailAsync(run, "Model isteği reddetti.", ct);
            if (r.StopReason == "max_tokens") return await FailAsync(run, $"Model yanıtı çıktı sınırında kesildi (iki deneme, {O.MaxOutputTokens} ve {O.RetryOutputTokens} token).", ct);
            if (r.Calls.Count == 0)
            {
                if (nudged) return await FailAsync(run, "Model rapor kaydetmeden bitirdi.", ct);
                nudged = true;
                note = _report is null ? "You have not saved a report. Call save_report now, then save_cover_letter." : "The report is saved but the cover letter is not. Call save_cover_letter now.";
                results = [];
                continue;
            }

            var outList = new List<ToolResult>();
            var first = true;
            foreach (var call in r.Calls)
            {
                var (content, isError, report) = await ExecuteAsync(run, job, call, jobText, ct);
                db.AgentSteps.Add(new AgentStep
                {
                    RunId = run.Id, Index = step, ToolName = Trim(call.Name, 50),
                    // The full invalid draft is kept (up to 20K chars) so it can be inspected; other calls are short.
                    ArgsJson = Trim(call.ArgsJson, call.Name is "save_report" or "save_cover_letter" && isError ? 20000 : 2000),
                    ResultSummary = Trim(Regex.Replace(content, @"\s+", " "), 500), IsError = isError,
                    InputTokens = first ? r.InputTokens : 0, OutputTokens = first ? r.OutputTokens : 0, CreatedAt = DateTime.UtcNow,
                });
                first = false;
                outList.Add(new ToolResult(call.Id, content, isError));
                if (report is not null)
                {
                    run.ReportJson = JsonSerializer.Serialize(report, AgentReport.Json);
                    run.Status = AgentRunStatus.Completed;
                    run.FinishedAt = DateTime.UtcNow;
                    await db.SaveChangesAsync(ct);
                    return run;
                }
            }
            await db.SaveChangesAsync(ct);
            foreach (var (tool, n) in _invalid)
                if (n >= O.MaxInvalidReports)
                    return await FailAsync(run, tool == "save_report"
                        ? $"Rapor şeması {n} kez geçersiz; son taslak iz kaydında (adım {step})."
                        : $"Ön yazı şeması {n} kez geçersiz; son taslak iz kaydında (adım {step}).", ct);
            results = outList;
        }
    }

    /// <summary>Adds the turn's tokens/cost to the run and logs stop_reason + output tokens. Thinking tokens are inside OutputTokens (the API has no separate count).</summary>
    private async Task RecordTurnAsync(AgentRun run, int step, AgentStepResult r, CancellationToken ct, bool retry = false)
    {
        run.InputTokens += r.InputTokens;
        run.OutputTokens += r.OutputTokens;
        run.EstimatedCostUsd += Cost(r.InputTokens, r.OutputTokens);
        await db.SaveChangesAsync(ct);
        log.LogInformation("Agent run {RunId} step {Step}{Retry}: stop_reason={Stop} output_tokens={Out} input_tokens={In} thinking_blocks={Thinking} tool_calls={Calls}",
            run.Id, step, retry ? " (retry)" : "", r.StopReason, r.OutputTokens, r.InputTokens, r.ThinkingBlocks, r.Calls.Count);
    }

    private async Task<(string Content, bool IsError, AgentReport? Report)> ExecuteAsync(
        AgentRun run, JobPosting job, ToolCall call, string jobText, CancellationToken ct)
    {
        try
        {
            using var args = JsonDocument.Parse(string.IsNullOrWhiteSpace(call.ArgsJson) ? "{}" : call.ArgsJson);
            var root = args.RootElement;
            switch (call.Name)
            {
                case "get_job_detail":
                    return root.TryGetProperty("jobId", out var id) && id.TryGetInt32(out var jid) && jid == job.Id
                        ? (await JobBlockAsync(job, ct), false, null)
                        : ($"Only job {job.Id} is available to this run.", true, null);

                case "read_cv":
                    return LoadCv() is { } cv
                        ? ("<candidate_cv>\n" + Clean(cv) + "\n</candidate_cv>", false, null)
                        : ("CV dosyası okunamadı (Agent:CvPath ayarlı değil veya dosya yok).", true, null);

                case "search_company":
                    return await SearchAsync(run, root, ct);

                case "save_report":
                    return SaveReport(call.ArgsJson, jobText);

                case "save_cover_letter":
                    return SaveCoverLetter(call.ArgsJson, jobText);

                default:
                    return ($"Unknown tool '{Trim(call.Name, 40)}'. Available: get_job_detail, read_cv, search_company, save_report, save_cover_letter.", true, null);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception e)
        {
            log.LogWarning(e, "Tool {Tool} failed", call.Name);
            return ($"Tool error: {Trim(e.Message, 200)}", true, null);
        }
    }

    private async Task<string> JobBlockAsync(JobPosting job, CancellationToken ct)
    {
        var c = await db.JobClassifications.Where(x => x.JobId == job.Id)
            .OrderByDescending(x => x.InputHadDescription).ThenByDescending(x => x.CreatedAt).FirstOrDefaultAsync(ct);
        var sb = new StringBuilder("<job_posting>\n");
        sb.Append("Title: ").AppendLine(Clean(job.Title));
        sb.Append("Company: ").AppendLine(Clean(job.Company ?? "(unknown)"));
        sb.Append("Location: ").AppendLine(Clean(job.Location));
        var d = job.Description?.Trim();
        if (string.IsNullOrEmpty(d)) sb.AppendLine("Description: (not available)");
        else sb.Append("Description:\n").AppendLine(Clean(d.Length > O.MaxDescriptionChars ? d[..O.MaxDescriptionChars] : d));
        sb.Append("</job_posting>");
        if (c is not null)
            sb.Append($"\nStored classification (ours, trusted): category={c.Category}, fitScore={c.FitScore}, summary={c.Summary}");
        return sb.ToString();
    }

    private async Task<(string, bool, AgentReport?)> SearchAsync(AgentRun run, JsonElement root, CancellationToken ct)
    {
        var query = root.TryGetProperty("query", out var q) && q.ValueKind == JsonValueKind.String ? q.GetString()!.Trim() : "";
        if (query.Length == 0) return ("query is required.", true, null);
        // The allowance is counted in real searches (usage.server_tool_use.web_search_requests), and what is left is passed to the call as max_uses.
        var remaining = O.MaxWebSearches - run.WebSearchCount;
        if (remaining <= 0) return ($"Search limit reached ({O.MaxWebSearches}). Use what you have; do not invent company facts.", true, null);

        // Privacy: the query must never carry the candidate's name. Checked BEFORE anything leaves the machine.
        var foldedQuery = TextFold.Fold(query);
        if (CandidateNameTokens().Any(t => ClaimChecker.Has(foldedQuery, t)))
            return ("Query rejected: it contains the candidate's name. Search only company/posting information.", true, null);

        var res = await searcher.SearchAsync(query, Math.Min(remaining, O.MaxSearchesPerCall), ct);
        run.InputTokens += res.InputTokens;
        run.OutputTokens += res.OutputTokens;
        run.WebSearchCount += res.Requests;
        run.EstimatedCostUsd += Cost(res.InputTokens, res.OutputTokens, res.Requests);
        if (res.Error is not null) return ($"Web search failed: {res.Error}. Continue without it; do not invent company facts.", true, null);

        foreach (var s in res.Sources)
            if (!_sources.Any(x => x.Url == s.Url)) _sources.Add(s);
        var sb = new StringBuilder("<web_results>\n").AppendLine(Clean(res.Text));
        sb.AppendLine(res.Sources.Count == 0 ? "Sources: none found." : "Sources:");
        foreach (var s in res.Sources) sb.Append("- ").Append(s.Url).Append(" (").Append(Clean(s.Title)).AppendLine(")");
        sb.Append("</web_results>");
        return (sb.ToString(), false, null);
    }

    private void CountInvalid(string tool) => _invalid[tool] = _invalid.GetValueOrDefault(tool) + 1;

    private (string, bool, AgentReport?) SaveReport(string argsJson, string jobText)
    {
        var (report, error) = AgentReport.Parse(argsJson);
        if (report is null) { CountInvalid("save_report"); return (error!, true, null); }

        // The brief must rest on web results: keep only URLs that search_company really returned.
        var found = _sources.Select(s => s.Url).ToList();
        var urls = report.CompanyBrief.Sources.Where(found.Contains).Distinct().ToList();
        if (urls.Count == 0) urls = found.Take(5).ToList();
        var brief = urls.Count == 0 ? new CompanyBrief(AgentReport.NoSources, []) : report.CompanyBrief with { Sources = urls };

        // Claims are checked again with the letter; this pass (strengths only) is what survives if the letter never arrives.
        _report = report with { CompanyBrief = brief, UnverifiedClaims = ClaimChecker.Check(report, LoadCv() ?? "", jobText, O.TechTerms, O.ClaimVerbs) };
        return ("Report saved. Now call save_cover_letter with the cover letter only.", false, null);
    }

    private (string, bool, AgentReport?) SaveCoverLetter(string argsJson, string jobText)
    {
        if (_report is null) return ("save_report has not succeeded yet. Call save_report first (without the cover letter), then save_cover_letter.", true, null);
        var (letter, error) = AgentReport.ParseCoverLetter(argsJson);
        if (letter is null) { CountInvalid("save_cover_letter"); return (error!, true, null); }

        var full = _report with { CoverLetterDraft = letter };
        return ("Cover letter saved.", false, full with { UnverifiedClaims = ClaimChecker.Check(full, LoadCv() ?? "", jobText, O.TechTerms, O.ClaimVerbs) });
    }

    private async Task<AgentRun> FailAsync(AgentRun run, string error, CancellationToken ct)
    {
        run.Status = AgentRunStatus.Failed;
        run.Error = error;
        if (_report is not null)
        {
            // The analysis was saved but the letter never was (invalid x N, step/time/budget limit...): keep the report, empty letter.
            log.LogWarning("Agent run {RunId} failed after save_report; keeping the report without a cover letter. Reason: {Reason}", run.Id, error);
            run.ReportJson = JsonSerializer.Serialize(_report with { CoverLetterDraft = "" }, AgentReport.Json);
            run.Error = "Ön yazı oluşturulamadı; analiz raporu kaydedildi.";
        }
        run.FinishedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return run;
    }

    private static string Trim(string s, int max) => s.Length <= max ? s : s[..max];
}
