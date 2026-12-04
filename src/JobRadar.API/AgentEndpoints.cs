using System.Text.Json;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;

namespace JobRadar.API;

public record AgentStepDto(int Index, string ToolName, string ArgsJson, string ResultSummary, bool IsError);

public record AgentRunDto(
    int Id, int JobId, AgentRunStatus Status, string Model, int StepCount, int InputTokens, int OutputTokens, int WebSearchCount,
    decimal EstimatedCostUsd, DateTime CreatedAt, DateTime? StartedAt, DateTime? FinishedAt, string? Error, JsonElement? Report, List<AgentStepDto> Steps);

/// <summary>The API only creates Pending runs and reads the trace; it never sees the LLM key (the Worker processes the runs).</summary>
public static class AgentEndpoints
{
    public static void MapAgentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/jobs/{id:int}/agent-runs", Start);
        app.MapGet("/api/jobs/{id:int}/agent-runs/latest", Latest);
        app.MapGet("/api/agent-runs/{id:int}", Get);
    }

    private static async Task<AgentRunDto> ToDto(JobRadarDbContext db, AgentRun r, CancellationToken ct)
    {
        var steps = await db.AgentSteps.Where(s => s.RunId == r.Id).OrderBy(s => s.Id)
            .Select(s => new AgentStepDto(s.Index, s.ToolName, s.ArgsJson, s.ResultSummary, s.IsError)).ToListAsync(ct);
        JsonElement? report = r.ReportJson is null ? null : JsonDocument.Parse(r.ReportJson).RootElement.Clone();
        return new(r.Id, r.JobId, r.Status, r.Model, r.StepCount, r.InputTokens, r.OutputTokens, r.WebSearchCount,
            r.EstimatedCostUsd, r.CreatedAt, r.StartedAt, r.FinishedAt, r.Error, report, steps);
    }

    private static async Task<IResult> Start(int id, JobRadarDbContext db, CancellationToken ct)
    {
        if (!await db.JobPostings.AnyAsync(j => j.Id == id, ct)) return Results.NotFound(new { error = "İlan bulunamadı." });
        // Double click / second tab: return the run that is already queued or running.
        var active = await db.AgentRuns.Where(r => r.JobId == id && (r.Status == AgentRunStatus.Pending || r.Status == AgentRunStatus.Running))
            .OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);
        if (active is not null) return Results.Ok(await ToDto(db, active, ct));

        var run = new AgentRun { JobId = id, CreatedAt = DateTime.UtcNow };
        db.AgentRuns.Add(run);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/agent-runs/{run.Id}", await ToDto(db, run, ct));
    }

    private static async Task<IResult> Latest(int id, JobRadarDbContext db, CancellationToken ct)
    {
        var run = await db.AgentRuns.Where(r => r.JobId == id).OrderByDescending(r => r.Id).FirstOrDefaultAsync(ct);
        return run is null ? Results.NoContent() : Results.Ok(await ToDto(db, run, ct)); // 204: this job has no run yet
    }

    private static async Task<IResult> Get(int id, JobRadarDbContext db, CancellationToken ct)
    {
        var run = await db.AgentRuns.FirstOrDefaultAsync(r => r.Id == id, ct);
        return run is null ? Results.NotFound(new { error = "Çalıştırma bulunamadı." }) : Results.Ok(await ToDto(db, run, ct));
    }
}
