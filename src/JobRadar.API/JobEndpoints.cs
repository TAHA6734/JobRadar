using System.Text.Json;
using JobRadar.DataAccess;
using JobRadar.Entity;
using Microsoft.EntityFrameworkCore;

namespace JobRadar.API;

public static class JobEndpoints
{
    public static void MapJobEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/jobs");
        g.MapGet("/", List);
        g.MapGet("/{id:int}", Get);
        g.MapPatch("/{id:int}/status", SetStatus);
        g.MapPatch("/{id:int}/filter-override", SetOverride);
        g.MapPatch("/{id:int}/label", SetLabel);
    }

    private static JobListItem ToItem(JobPosting j, JobClassification? c = null) => new(
        j.Id, j.Title, j.Company, j.Location, j.Source, j.SeenInSources, j.ExternalUrl,
        j.Status, j.FilterStatus, j.FilterReason, j.FilterOverride, j.FilterOverride ?? j.FilterStatus,
        j.IsInternship, j.FirstSeenAt, j.PostedAt,
        j.HumanIsNewGradFriendly, j.HumanCategory, j.HumanIsSoftwareRole,
        j.HumanIsNewGradFriendly != null && j.HumanCategory != null && j.HumanIsSoftwareRole != null,
        c?.FitScore, c?.Category, c?.InputHadDescription);

    private static IQueryable<JobClassification> Latest(JobRadarDbContext db, int jobId) =>
        db.JobClassifications.Where(c => c.JobId == jobId).OrderByDescending(c => c.InputHadDescription).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id);

    private static ClassificationDto ToDto(JobClassification c) => new(
        c.IsNewGradFriendly, c.Category, c.FitScore, c.Summary, c.Reasoning,
        JsonSerializer.Deserialize<string[]>(c.TechStack) ?? [], c.Model, c.PromptVersion, c.InputHadDescription, c.CreatedAt, c.IsSoftwareRole, c.Confidence);

    private static async Task<IResult> List(
        JobRadarDbContext db, FilterStatus? filterStatus, JobStatus? status, bool? isInternship, string? source,
        string? q, bool? labeled, string? sort, string? dir, int page = 1, int pageSize = 25)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.JobPostings.AsNoTracking().AsQueryable();

        if (filterStatus is { } fs) query = query.Where(j => (j.FilterOverride ?? j.FilterStatus) == fs);
        if (status is { } st) query = query.Where(j => j.Status == st);
        if (isInternship is { } intern) query = query.Where(j => j.IsInternship == intern);
        if (!string.IsNullOrWhiteSpace(source)) query = query.Where(j => j.SeenInSources.Contains(source));
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(j => j.Title.Contains(q) || (j.Company != null && j.Company.Contains(q)));
        if (labeled is { } lab)
            query = lab
                ? query.Where(j => j.HumanIsNewGradFriendly != null && j.HumanCategory != null && j.HumanIsSoftwareRole != null)
                : query.Where(j => j.HumanIsNewGradFriendly == null || j.HumanCategory == null || j.HumanIsSoftwareRole == null);

        var desc = !string.Equals(dir, "asc", StringComparison.OrdinalIgnoreCase);
        query = (sort?.ToLowerInvariant()) switch
        {
            // Labeling queue: effectively Passed/Pending first, then Rejected, each by id.
            "labelqueue" => query.OrderBy(j => (j.FilterOverride ?? j.FilterStatus) == FilterStatus.Rejected ? 1 : 0).ThenBy(j => j.Id),
            // Highest LLM fit score first; unclassified jobs last.
            "fitscore" => desc
                ? query.OrderBy(j => db.JobClassifications.Where(c => c.JobId == j.Id).OrderByDescending(c => c.InputHadDescription).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Select(c => (int?)c.FitScore).FirstOrDefault() == null ? 1 : 0)
                    .ThenByDescending(j => db.JobClassifications.Where(c => c.JobId == j.Id).OrderByDescending(c => c.InputHadDescription).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Select(c => (int?)c.FitScore).FirstOrDefault()).ThenByDescending(j => j.Id)
                : query.OrderBy(j => db.JobClassifications.Where(c => c.JobId == j.Id).OrderByDescending(c => c.InputHadDescription).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Select(c => (int?)c.FitScore).FirstOrDefault() == null ? 1 : 0)
                    .ThenBy(j => db.JobClassifications.Where(c => c.JobId == j.Id).OrderByDescending(c => c.InputHadDescription).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Select(c => (int?)c.FitScore).FirstOrDefault()).ThenBy(j => j.Id),
            "postedat" => desc ? query.OrderByDescending(j => j.PostedAt).ThenByDescending(j => j.Id) : query.OrderBy(j => j.PostedAt).ThenBy(j => j.Id),
            "title" => desc ? query.OrderByDescending(j => j.Title) : query.OrderBy(j => j.Title),
            "company" => desc ? query.OrderByDescending(j => j.Company) : query.OrderBy(j => j.Company),
            _ => desc ? query.OrderByDescending(j => j.FirstSeenAt).ThenByDescending(j => j.Id) : query.OrderBy(j => j.FirstSeenAt).ThenBy(j => j.Id),
        };

        var total = await query.CountAsync();
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var ids = rows.Select(r => r.Id).ToList();
        var latest = (await db.JobClassifications.AsNoTracking().Where(c => ids.Contains(c.JobId)).ToListAsync())
            .GroupBy(c => c.JobId).ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.InputHadDescription).ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).First());
        return Results.Ok(new PagedResult<JobListItem>(rows.Select(r => ToItem(r, latest.GetValueOrDefault(r.Id))).ToList(), total, page, pageSize));
    }

    private static async Task<IResult> Get(JobRadarDbContext db, int id)
    {
        var j = await db.JobPostings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (j is null) return NotFound();
        var c = await Latest(db, id).AsNoTracking().FirstOrDefaultAsync();
        return Results.Ok(new JobDetail(ToItem(j, c), j.Description, j.FilterOverrideNote, j.LabeledAt, c is null ? null : ToDto(c)));
    }

    private static async Task<IResult> SetStatus(JobRadarDbContext db, int id, StatusRequest req)
    {
        if (!Enum.TryParse<JobStatus>(req.Status, ignoreCase: true, out var st) || !Enum.IsDefined(st))
            return Bad("Geçersiz durum. Geçerli değerler: Yeni, Ilgileniyorum, Basvurdum, Elendi.");
        var j = await db.JobPostings.FindAsync(id);
        if (j is null) return NotFound();
        j.Status = st;
        await db.SaveChangesAsync();
        return Results.Ok(ToItem(j, await Latest(db, id).AsNoTracking().FirstOrDefaultAsync()));
    }

    private static async Task<IResult> SetOverride(JobRadarDbContext db, int id, FilterOverrideRequest req)
    {
        FilterStatus? value = null;
        if (req.Override is not null)
        {
            if (!Enum.TryParse<FilterStatus>(req.Override, ignoreCase: true, out var fs) || fs == FilterStatus.Pending || !Enum.IsDefined(fs))
                return Bad("Geçersiz değer. Geçerli değerler: Passed, Rejected veya null (kurala bırak).");
            value = fs;
        }
        var j = await db.JobPostings.FindAsync(id);
        if (j is null) return NotFound();
        j.FilterOverride = value;
        j.FilterOverrideNote = value is null || string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim()[..Math.Min(req.Note.Trim().Length, 500)];
        await db.SaveChangesAsync();
        return Results.Ok(ToItem(j, await Latest(db, id).AsNoTracking().FirstOrDefaultAsync()));
    }

    private static async Task<IResult> SetLabel(JobRadarDbContext db, int id, LabelRequest req)
    {
        var given = (req.IsNewGradFriendly is null ? 0 : 1) + (req.Category is null ? 0 : 1) + (req.IsSoftwareRole is null ? 0 : 1);
        if (given is not (0 or 3))
            return Bad("Etiket için yeni mezuna uygunluk, kategori ve yazılım işi bilgisinin üçü de gerekli (ya da üçü de boş).");
        if (req.Category is not null && !JobCategories.All.Contains(req.Category))
            return Bad("Geçersiz kategori. Geçerli değerler: " + string.Join(", ", JobCategories.All));
        var j = await db.JobPostings.FindAsync(id);
        if (j is null) return NotFound();
        j.HumanIsNewGradFriendly = req.IsNewGradFriendly;
        j.HumanCategory = req.Category;
        j.HumanIsSoftwareRole = req.IsSoftwareRole;
        j.LabeledAt = req.Category is null ? null : DateTime.UtcNow;
        await db.SaveChangesAsync();
        return Results.Ok(ToItem(j, await Latest(db, id).AsNoTracking().FirstOrDefaultAsync()));
    }

    private static IResult NotFound() => Results.NotFound(new { error = "İlan bulunamadı." });
    private static IResult Bad(string msg) => Results.BadRequest(new { error = msg });
}
