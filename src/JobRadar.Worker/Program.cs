using JobRadar.Business;
using JobRadar.Business.Collectors.JSearch;
using JobRadar.DataAccess;
using JobRadar.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<JSearchOptions>()
    .Bind(builder.Configuration.GetSection(JSearchOptions.Section))
    .Validate(o => !string.IsNullOrWhiteSpace(o.ApiKey),
        "JSearch:ApiKey is missing. Set it with: dotnet user-secrets set \"JSearch:ApiKey\" \"<key>\"")
    .Validate(o => o.Queries.Count > 0, "JSearch:Queries is empty")
    .ValidateOnStart();

builder.Services.AddDataAccess(builder.Configuration.GetConnectionString("JobRadarDb")
    ?? throw new InvalidOperationException("ConnectionStrings:JobRadarDb is missing"));
builder.Services.AddJobCollection();
builder.Services.AddHostedService<DailyCollectorWorker>();

builder.Build().Run();
