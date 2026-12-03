using JobRadar.Business;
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
builder.Services.AddDataAccess(builder.Configuration.GetConnectionString("JobRadarDb")
    ?? throw new InvalidOperationException("ConnectionStrings:JobRadarDb is missing"));
builder.Services.AddJobCollection();
builder.Services.AddOptions<GmailOptions>().Bind(builder.Configuration.GetSection(GmailOptions.Section));
if (string.IsNullOrWhiteSpace(builder.Configuration[$"{GmailOptions.Section}:CredentialsPath"]))
    Console.WriteLine("Gmail:CredentialsPath is not set; Gmail collector disabled (JSearch only).");
else
    builder.Services.AddGmailCollection();
builder.Services.AddHostedService<DailyCollectorWorker>();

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

// Eval against human labels; writes docs/eval/eval-YYYY-MM-DD.md (run from the repo root): -- eval
if (args.Contains("eval"))
{
    var bi = Array.IndexOf(args, "--baseline");
    var baseline = bi >= 0 && bi + 1 < args.Length ? args[bi + 1] : null;
    using var scope = host.Services.CreateScope();
    var (r, path) = await scope.ServiceProvider.GetRequiredService<EvalService>().RunAsync(Path.Combine("docs", "eval"), CancellationToken.None, baseline);
    Console.WriteLine($"n={r.N} llm-n={r.LlmN} rule-F1={r.Rule.F1:F3} llm-F1={r.Llm.F1:F3} combined-F1={r.Combined.F1:F3} cost=${r.Run.CostUsd:F4}" + (r.Comparison is { } c ? $" {c.BaselineVersion}-F1={c.Baseline.F1:F3} {c.CurrentVersion}-F1={c.Current.F1:F3}" : ""));
    if (Math.Min(r.N, r.LlmN) < EvalReport.MinSample) Console.WriteLine("Örneklem küçük, sonuçlar yönlendirici değil.");
    Console.WriteLine("Report: " + path);
    return;
}

host.Run();
