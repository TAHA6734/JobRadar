using System.Text.Json;
using JobRadar.Entity;

namespace JobRadar.Business.Classification;

public record ClassificationData(
    bool IsNewGradFriendly, string Category, int FitScore, string Summary, string Reasoning, string[] TechStack);

public static class ClassifierSchema
{
    /// <summary>Numeric ranges are not expressed in the schema (structured outputs limits); Validate enforces them.</summary>
    public static readonly string Json = JsonSerializer.Serialize(new
    {
        type = "object",
        properties = new
        {
            isNewGradFriendly = new { type = "boolean" },
            category = new { type = "string", @enum = JobCategories.All },
            fitScore = new { type = "integer" },
            summary = new { type = "string" },
            reasoning = new { type = "string" },
            techStack = new { type = "array", items = new { type = "string" } },
        },
        required = new[] { "isNewGradFriendly", "category", "fitScore", "summary", "reasoning", "techStack" },
        additionalProperties = false,
    });

    /// <summary>Strict validation of the model's JSON. Returns null data and an error message when invalid.</summary>
    public static (ClassificationData? Data, string? Error) Validate(string json)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException e) { return (null, "Not valid JSON: " + e.Message); }

        using (doc)
        {
            var r = doc.RootElement;
            if (r.ValueKind != JsonValueKind.Object) return (null, "Root is not an object");

            if (!r.TryGetProperty("isNewGradFriendly", out var ng) || ng.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return (null, "isNewGradFriendly missing or not a boolean");
            if (!r.TryGetProperty("category", out var cat) || cat.ValueKind != JsonValueKind.String || !JobCategories.All.Contains(cat.GetString()))
                return (null, "category missing or not one of the allowed values");
            if (!r.TryGetProperty("fitScore", out var fs) || fs.ValueKind != JsonValueKind.Number || !fs.TryGetInt32(out var score) || score is < 0 or > 100)
                return (null, "fitScore missing or not an integer 0-100");
            if (!r.TryGetProperty("summary", out var sum) || sum.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(sum.GetString()))
                return (null, "summary missing or empty");
            if (!r.TryGetProperty("reasoning", out var rea) || rea.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(rea.GetString()))
                return (null, "reasoning missing or empty");
            if (!r.TryGetProperty("techStack", out var ts) || ts.ValueKind != JsonValueKind.Array || ts.EnumerateArray().Any(x => x.ValueKind != JsonValueKind.String))
                return (null, "techStack missing or not an array of strings");

            return (new ClassificationData(ng.GetBoolean(), cat.GetString()!, score, sum.GetString()!.Trim(), rea.GetString()!.Trim(),
                ts.EnumerateArray().Select(x => x.GetString()!.Trim()).Where(x => x.Length > 0).ToArray()), null);
        }
    }
}
