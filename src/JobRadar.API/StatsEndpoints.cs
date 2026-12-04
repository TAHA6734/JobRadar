using JobRadar.Business.Agent;
using JobRadar.Business.Classification;
using JobRadar.Business.Collectors.JSearch;
using JobRadar.Business.Collectors.LinkedInEmail;
using JobRadar.DataAccess;
using Microsoft.EntityFrameworkCore;

namespace JobRadar.API;

public static class StatsEndpoints
{
    public static void MapStatsEndpoints(this IEndpointRouteBuilder app) => app.MapGet("/api/stats", Get);

    private static async Task<IResult> Get(JobRadarDbContext db, IConfiguration config)
    {
        var jobs = db.JobPostings.AsNoTracking();

        var bySource = new Dictionary<string, int>
        {
            [JSearchMapper.Source] = await jobs.CountAsync(j => j.SeenInSources.Contains(JSearchMapper.Source)),
            [LinkedInEmailParser.Source] = await jobs.CountAsync(j => j.SeenInSources.Contains(LinkedInEmailParser.Source)),
        };
        var byFilter = (await jobs.GroupBy(j => j.FilterOverride ?? j.FilterStatus)
            .Select(g => new { g.Key, N = g.Count() }).ToListAsync()).ToDictionary(x => x.Key.ToString(), x => x.N);
        var byStatus = (await jobs.GroupBy(j => j.Status)
            .Select(g => new { g.Key, N = g.Count() }).ToListAsync()).ToDictionary(x => x.Key.ToString(), x => x.N);

        var runs = await db.CollectorRuns.AsNoTracking().ToListAsync();
        var last = runs.GroupBy(r => r.Source).Select(g => g.OrderByDescending(r => r.RanAt).First())
            .Select(r => new RunInfo(r.Source, r.RanAt, r.RequestCount, r.Fetched, r.Inserted, r.Error)).ToList();

        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var used = runs.Where(r => r.Source == JSearchMapper.Source && r.RanAt >= monthStart).Sum(r => r.RequestCount);
        var reauth = last.Any(r => r.Source == LinkedInEmailParser.Source && r.Error == GmailCollector.ReauthError);

        return Results.Ok(new StatsResponse(
            await jobs.CountAsync(),
            await jobs.CountAsync(j => j.HumanIsNewGradFriendly != null && j.HumanCategory != null && j.HumanIsSoftwareRole != null),
            bySource, byFilter, byStatus, last, used, JSearchOptions.MonthlyRequestLimit, reauth,
            await ClassificationService.MonthToDateSpendAsync(db, now, default), config.GetValue("Llm:MonthlyBudgetUsd", 2m),
            await AgentRunner.MonthToDateSpendAsync(db, now, default), config.GetValue("Agent:MonthlyBudgetUsd", 1m)));
    }
}
