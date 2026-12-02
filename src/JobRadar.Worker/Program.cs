using JobRadar.Business;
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

host.Run();
