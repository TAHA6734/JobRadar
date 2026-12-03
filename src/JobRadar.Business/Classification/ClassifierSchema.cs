using System.Text.Json;
using JobRadar.Entity;

namespace JobRadar.Business.Classification;

public record ClassificationData(
    bool IsNewGradFriendly, string Category, int FitScore, string Summary, string Reasoning, string[] TechStack,
    bool? IsSoftwareRole = null, string? Confidence = null);

/// <summary>Schema and validation depend on the prompt version: v1 is frozen (7 categories, no isSoftwareRole/confidence).</summary>
public static class ClassifierSchema
{
    public static readonly string[] Confidences = ["low", "medium", "high"];

    /// <summary>Numeric ranges are not expressed in the schema (structured outputs limits); Validate enforces them.</summary>
    public static string For(string promptVersion)
    {
        var v2 = promptVersion != "v1";
        var props = new Dictionary<string, object>
        {
            ["isNewGradFriendly"] = new { type = "boolean" },
            ["category"] = new { type = "string", @enum = JobCategories.For(promptVersion) },
            ["fitScore"] = new { type = "integer" },
            ["summary"] = new { type = "string" },
            ["reasoning"] = new { type = "string" },
            ["techStack"] = new { type = "array", items = new { type = "string" } },
        };
        var required = new List<string> { "isNewGradFriendly", "category", "fitScore", "summary", "reasoning", "techStack" };
        if (v2)
        {
            props["isSoftwareRole"] = new { type = "boolean" };
            props["confidence"] = new { type = "string", @enum = Confidences };
            required.Add("isSoftwareRole");
            required.Add("confidence");
        }
        return JsonSerializer.Serialize(new { type = "object", properties = props, required, additionalProperties = false });
    }

    /// <summary>Strict validation of the model's JSON. Returns null data and an error message when invalid.</summary>
    public static (ClassificationData? Data, string? Error) Validate(string json, string promptVersion = "v2")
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
            if (!r.TryGetProperty("category", out var cat) || cat.ValueKind != JsonValueKind.String || !JobCategories.For(promptVersion).Contains(cat.GetString()))
                return (null, "category missing or not one of the allowed values");
            if (!r.TryGetProperty("fitScore", out var fs) || fs.ValueKind != JsonValueKind.Number || !fs.TryGetInt32(out var score) || score is < 0 or > 100)
                return (null, "fitScore missing or not an integer 0-100");
            if (!r.TryGetProperty("summary", out var sum) || sum.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(sum.GetString()))
                return (null, "summary missing or empty");
            if (!r.TryGetProperty("reasoning", out var rea) || rea.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(rea.GetString()))
                return (null, "reasoning missing or empty");
            if (!r.TryGetProperty("techStack", out var ts) || ts.ValueKind != JsonValueKind.Array || ts.EnumerateArray().Any(x => x.ValueKind != JsonValueKind.String))
                return (null, "techStack missing or not an array of strings");

            bool? software = null;
            string? confidence = null;
            if (promptVersion != "v1")
            {
                if (!r.TryGetProperty("isSoftwareRole", out var sw) || sw.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    return (null, "isSoftwareRole missing or not a boolean");
                if (!r.TryGetProperty("confidence", out var cf) || cf.ValueKind != JsonValueKind.String || !Confidences.Contains(cf.GetString()))
                    return (null, "confidence missing or not low/medium/high");
                software = sw.GetBoolean();
                confidence = cf.GetString();
            }

            return (new ClassificationData(ng.GetBoolean(), cat.GetString()!, score, sum.GetString()!.Trim(), rea.GetString()!.Trim(),
                ts.EnumerateArray().Select(x => x.GetString()!.Trim()).Where(x => x.Length > 0).ToArray(), software, confidence), null);
        }
    }
}
