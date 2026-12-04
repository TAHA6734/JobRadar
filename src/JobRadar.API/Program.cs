using System.Text.Json.Serialization;
using JobRadar.API;
using JobRadar.DataAccess;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDataAccess(builder.Configuration.GetConnectionString("JobRadarDb")
    ?? throw new InvalidOperationException("ConnectionStrings:JobRadarDb is missing"));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? ["http://localhost:5173"])
    .AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();
app.MapJobEndpoints();
app.MapStatsEndpoints();
app.MapAgentEndpoints();
app.Run();

public partial class Program; // for WebApplicationFactory in tests
