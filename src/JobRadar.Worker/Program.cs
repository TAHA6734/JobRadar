using JobRadar.Business;
using JobRadar.Business.Agent;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;
using JobRadar.Business.Classification;
using JobRadar.Business.Eval;
using JobRadar.Business.Llm;
using JobRadar.Business.Collectors.JSearch;
using JobRadar.Business.Collectors.LinkedInEmail;
using JobRadar.Business.Filtering;
using JobRadar.Business.Services;
using JobRadar.DataAccess;
using JobRadar.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<JSearchOptions>()
    .Bind(builder.Configuration.GetSection(JSearchOptions.Section))
    .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey),
        "JSearch:ApiKey is missing. Set it with: dotnet user-secrets set \"JSearch:ApiKey\" \"<key>\"")
    .Validate(o => o.Queries.Count > 0, "JSearch:Queries is empty")
    .ValidateOnStart();

builder.Services.AddOptions<FilterOptions>()
    .Bind(builder.Configuration.GetSection(FilterOptions.Section))
    .Validate(o => o.TitleBlacklist.Count > 0, "Filter:TitleBlacklist is empty")
    .ValidateOnStart();

builder.Services.AddOptions<LlmOptions>().Bind(builder.Configuration.GetSection(LlmOptions.Section));
builder.Services.AddLlm();
builder.Services.AddOptions<AgentOptions>().Bind(builder.Configuration.GetSection(AgentOptions.Section));
builder.Services.AddAgent();
builder.Services.AddDataAccess(builder.Configuration.GetConnectionString("JobRadarDb")
    ?? throw new InvalidOperationException("ConnectionStrings:JobRadarDb is missing"));
builder.Services.AddJobCollection();
builder.Services.AddOptions<GmailOptions>().Bind(builder.Configuration.GetSection(GmailOptions.Section));
if (string.IsNullOrWhiteSpace(builder.Configuration[$"{GmailOptions.Section}:CredentialsPath"]))
    Console.WriteLine("Gmail:CredentialsPath is not set; Gmail collector disabled (JSearch only).");
else
    builder.Services.AddGmailCollection();
builder.Services.AddHostedService<DailyCollectorWorker>();
if (string.IsNullOrWhiteSpace(builder.Configuration["Llm:ApiKey"]))
    Console.WriteLine("Llm:ApiKey is not set; Application Assistant worker disabled.");
else
    builder.Services.AddHostedService<AgentRunWorker>();

var host = builder.Build();

// One-off interactive OAuth login: dotnet run --project src/JobRadar.Worker -- gmail-login
if (args.Contains("gmail-login"))
{
    var auth = host.Services.GetService<GmailAuth>()
        ?? throw new InvalidOperationException("Set Gmail:CredentialsPath and Gmail:TokenDirectory with dotnet user-secrets first.");
    await auth.LoginInteractiveAsync(CancellationToken.None);
    Console.WriteLine("Gmail token saved.");
    return;
}

// Backfill CanonicalKey, merge duplicates and re-apply the filter: -- reprocess [--dry-run]
if (args.Contains("reprocess"))
{
    var dryRun = args.Contains("--dry-run");
    using var scope = host.Services.CreateScope();
    var summary = await scope.ServiceProvider.GetRequiredService<JobReprocessService>().RunAsync(dryRun, CancellationToken.None);
    foreach (var m in summary.Merges) Console.WriteLine("merge  " + m);
    Console.WriteLine($"{(dryRun ? "[dry-run] " : "")}rows={summary.Total} deleted-duplicates={summary.Deleted} " +
                      $"passed={summary.Passed} rejected={summary.Rejected} internships={summary.Internships}");
    return;
}

// LLM classification of effectively-Passed jobs: -- classify [--limit N] [--dry-run]
if (args.Contains("classify"))
{
    var dryRun = args.Contains("--dry-run");
    int? limit = null;
    var li = Array.IndexOf(args, "--limit");
    if (li >= 0 && li + 1 < args.Length && int.TryParse(args[li + 1], out var n) && n > 0) limit = n;
    using var scope = host.Services.CreateScope();
    var s = await scope.ServiceProvider.GetRequiredService<ClassificationService>().RunPendingAsync(limit, dryRun, CancellationToken.None);
    foreach (var d in s.Dry) Console.WriteLine("candidate  " + d);
    Console.WriteLine($"{(dryRun ? "[dry-run] " : "")}candidates={s.Candidates} classified={s.Classified} failed={s.Failed} " +
                      $"budget-stopped={s.BudgetStopped} month-spend=${s.SpentThisMonthUsd:F4}");
    return;
}

// Application Assistant for one job: -- assist --job N [--dry-run]
if (args.Contains("assist"))
{
    var ji = Array.IndexOf(args, "--job");
    if (ji < 0 || ji + 1 >= args.Length || !int.TryParse(args[ji + 1], out var jobId)) { Console.WriteLine("Usage: assist --job N [--dry-run]"); return; }
    var dryRun = args.Contains("--dry-run");
    using var scope = host.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<JobRadar.DataAccess.JobRadarDbContext>();
    var ao = scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<AgentOptions>>().Value;
    var job = await db.JobPostings.FirstOrDefaultAsync(j => j.Id == jobId);
    if (job is null) { Console.WriteLine($"Job #{jobId} not found."); return; }
    var spent = await AgentRunner.MonthToDateSpendAsync(db, DateTime.UtcNow, CancellationToken.None);
    if (dryRun)
    {
        Console.WriteLine($"[dry-run] job #{job.Id} {job.Title} ({job.Company}) description={(job.Description?.Length ?? 0)} chars");
        Console.WriteLine($"[dry-run] model={ao.Model} prompt={ao.PromptFile} cv={(File.Exists(ao.CvPath) ? "found" : "MISSING (Agent:CvPath)")} " +
                          $"api-key={(string.IsNullOrWhiteSpace(host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobRadar.Business.Llm.LlmOptions>>().Value.ApiKey) ? "MISSING" : "set")}");
        Console.WriteLine($"[dry-run] limits: steps={ao.MaxSteps} seconds={ao.MaxRunSeconds} searches={ao.MaxWebSearches}; month-spend=${spent:F4} of ${ao.MonthlyBudgetUsd:F2}");
        return;
    }
    var run = new AgentRun { JobId = jobId, CreatedAt = DateTime.UtcNow };
    db.AgentRuns.Add(run);
    await db.SaveChangesAsync();
    await AgentRunner.TryClaimAsync(db, run.Id, CancellationToken.None);
    using var runScope = host.Services.CreateScope();
    var done = await runScope.ServiceProvider.GetRequiredService<AgentRunner>().RunAsync(run.Id, CancellationToken.None);
    var rdb = runScope.ServiceProvider.GetRequiredService<JobRadar.DataAccess.JobRadarDbContext>();
    foreach (var st in await rdb.AgentSteps.Where(x => x.RunId == run.Id).OrderBy(x => x.Id).ToListAsync())
        Console.WriteLine($"step {st.Index} {st.ToolName}{(st.IsError ? " [ERROR]" : "")} {st.ArgsJson} -> {st.ResultSummary}");
    Console.WriteLine($"run #{done.Id} {done.Status} steps={done.StepCount} tokens={done.InputTokens}/{done.OutputTokens} searches={done.WebSearchCount} cost=${done.EstimatedCostUsd:F4}");
    if (done.Error is not null) Console.WriteLine("Error: " + done.Error);
    if (done.ReportJson is not null) Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(System.Text.Json.JsonDocument.Parse(done.ReportJson).RootElement, new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    return;
}

// Eval against human labels; writes <repo root>/docs/eval/eval-YYYY-MM-DD.md (repo root = nearest parent with JobRadar.slnx, so the cwd does not matter): -- eval
if (args.Contains("eval"))
{
    var bi = Array.IndexOf(args, "--baseline");
    var baseline = bi >= 0 && bi + 1 < args.Length ? args[bi + 1] : null;
    using var scope = host.Services.CreateScope();
    var (r, path) = await scope.ServiceProvider.GetRequiredService<EvalService>().RunAsync(Path.Combine(FindRepoRoot(), "docs", "eval"), CancellationToken.None, baseline);
    Console.WriteLine($"n={r.N} llm-n={r.LlmN} rule-F1={r.Rule.F1:F3} llm-F1={r.Llm.F1:F3} combined-F1={r.Combined.F1:F3} cost=${r.Run.CostUsd:F4}" + (r.Comparison is { } c ? $" {c.BaselineVersion}-F1={c.Baseline.F1:F3} {c.CurrentVersion}-F1={c.Current.F1:F3}" : ""));
    if (Math.Min(r.N, r.LlmN) < EvalReport.MinSample) Console.WriteLine("Örneklem küçük, sonuçlar yönlendirici değil.");
    Console.WriteLine("Report: " + path);
    return;
}

host.Run();

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "JobRadar.slnx"))) return dir.FullName;
    return Directory.GetCurrentDirectory(); // not inside the repo: fall back to ./docs/eval
}
