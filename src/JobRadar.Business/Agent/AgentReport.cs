using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using JobRadar.Business.Filtering;

namespace JobRadar.Business.Agent;

public record Strength(string Claim, string CvEvidence);
public record Gap(string Skill, string LearningTip);
public record CompanyBrief(string Text, List<string> Sources);
public record UnverifiedClaim(string Term, string Where, bool InJobPosting);

public record AgentReport(
    string FitSummary, List<Strength> Strengths, List<Gap> Gaps, CompanyBrief CompanyBrief,
    string CoverLetterDraft, List<string> InterviewQuestions, List<UnverifiedClaim>? UnverifiedClaims = null)
{
    public const string NoSources = "Kaynak bulunamadı.";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    /// <summary>Input schema of the save_report tool.</summary>
    public const string Schema = """
    {"type":"object","additionalProperties":false,
     "required":["fitSummary","strengths","gaps","companyBrief","coverLetterDraft","interviewQuestions"],
     "properties":{
      "fitSummary":{"type":"string","description":"2-4 sentences: how well the candidate fits this posting."},
      "strengths":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["claim","cvEvidence"],
        "properties":{"claim":{"type":"string"},"cvEvidence":{"type":"string","description":"Concrete evidence quoted or paraphrased from the CV."}}}},
      "gaps":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["skill","learningTip"],
        "properties":{"skill":{"type":"string"},"learningTip":{"type":"string","description":"One short learning suggestion."}}}},
      "companyBrief":{"type":"object","additionalProperties":false,"required":["text","sources"],
        "properties":{"text":{"type":"string","description":"Only facts from web search results; 'Kaynak bulunamadı.' if there are none."},
                      "sources":{"type":"array","items":{"type":"string"},"description":"URLs returned by search_company."}}},
      "coverLetterDraft":{"type":"string","description":"Turkish if the posting is Turkish, else English. Use [E-POSTA] and [TELEFON] placeholders."},
      "interviewQuestions":{"type":"array","items":{"type":"string"},"description":"3 to 5 questions."}}}
    """;

    private static readonly JsonSerializerOptions Raw = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private enum Kind { Text, Array, Object }

    // Field name -> expected JSON kind + the shape shown to the model in error messages.
    private static readonly (string Field, Kind Kind, string Shape)[] Fields =
    [
        ("fitSummary", Kind.Text, "a plain text string"),
        ("strengths", Kind.Array, """[{"claim":"...","cvEvidence":"..."}]"""),
        ("gaps", Kind.Array, """[{"skill":"...","learningTip":"..."}]"""),
        ("companyBrief", Kind.Object, """{"text":"...","sources":["https://..."]}"""),
        ("coverLetterDraft", Kind.Text, "a plain text string"),
        ("interviewQuestions", Kind.Array, """["question 1","question 2","question 3"] (3 to 5 strings)"""),
    ];

    // The model once leaked its own field names as XML tags into a string value ("...</fitSummary>\n<strengths>...").
    private static readonly Regex LeakedTag = new(@"</?\s*(fitSummary|strengths|gaps|companyBrief|coverLetterDraft|interviewQuestions|claim|cvEvidence|skill|learningTip|sources)\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Seen live with strict mode on (claude-haiku-5-5, 3 of 4 runs): the JSON is valid, but a string value runs on past its real text,
    // e.g. "...[AD SOYAD]</coverLetterDraft> <interviewQuestions>[...]" - the model writes the next fields inline too. Those fields also
    // exist as real properties, so everything from the first leaked field tag on is a duplicate and is cut.
    private static readonly Regex LeadingTag = new(@"^\s*<\s*(fitSummary|strengths|gaps|companyBrief|coverLetterDraft|interviewQuestions|claim|cvEvidence|skill|learningTip|sources)\s*>\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static void CleanStrings(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject o:
                foreach (var key in o.Select(p => p.Key).ToList())
                {
                    if (o[key] is JsonValue v && v.GetValueKind() == JsonValueKind.String) o[key] = CleanString(v.GetValue<string>());
                    else CleanStrings(o[key]);
                }
                break;
            case JsonArray a:
                for (var i = 0; i < a.Count; i++)
                {
                    if (a[i] is JsonValue v && v.GetValueKind() == JsonValueKind.String) a[i] = CleanString(v.GetValue<string>());
                    else CleanStrings(a[i]);
                }
                break;
        }
    }

    public static string CleanString(string s)
    {
        s = LeadingTag.Replace(s, "");
        var leak = LeakedTag.Match(s);
        return (leak.Success ? s[..leak.Index] : s).TrimEnd();
    }

    private static string Describe(JsonNode? n) => n switch
    {
        null => "null", JsonArray => "an array", JsonObject => "an object", JsonValue v when v.GetValueKind() == JsonValueKind.String => "a string", _ => "a " + ((JsonValue)n).GetValueKind().ToString().ToLowerInvariant(),
    };

    /// <summary>
    /// Returns the parsed report or a short message naming the field and the expected shape (the model may fix the call and retry).
    /// Lenient only where safe: an array/object field that arrives as a JSON string is parsed once (known fields only).
    /// </summary>
    public static (AgentReport? Report, string? Error) Parse(string json)
    {
        JsonObject? root;
        try { root = JsonNode.Parse(json) as JsonObject; }
        catch (JsonException e) { return (null, "save_report input is not valid JSON: " + e.Message.Split('|')[0].Trim()); }
        if (root is null) return (null, "save_report input must be a JSON object with the report fields.");

        foreach (var (field, kind, shape) in Fields)
        {
            if (!root.TryGetPropertyValue(field, out var node) || node is null) return (null, $"{field} is missing. Expected: {shape}");
            node = Unwrap(root, field, node, kind);
            var ok = kind switch { Kind.Array => node is JsonArray, Kind.Object => node is JsonObject, _ => node is JsonValue v && v.GetValueKind() == JsonValueKind.String };
            if (!ok) return (null, $"{field} must be {(kind == Kind.Array ? "a JSON array" : kind == Kind.Object ? "a JSON object" : "a plain text string")}, not {Describe(node)}. Expected: {shape}");
        }

        var brief = (JsonObject)root["companyBrief"]!;
        if (brief["sources"] is { } src) Unwrap(brief, "sources", src, Kind.Array);
        if (brief["sources"] is not JsonArray) return (null, $"companyBrief.sources must be a JSON array of URL strings, not {Describe(brief["sources"])}. Expected: {Fields[3].Shape}");

        CleanStrings(root);

        AgentReport? r;
        try { r = root.Deserialize<AgentReport>(Json); }
        catch (JsonException e)
        {
            var field = Fields.FirstOrDefault(f => (e.Path ?? "").StartsWith("$." + f.Field));
            return (null, $"Field '{(e.Path ?? "$").TrimStart('$', '.')}' has the wrong type or shape." + (field.Field is null ? "" : $" Expected {field.Field}: {field.Shape}"));
        }
        if (r is null || string.IsNullOrWhiteSpace(r.FitSummary) || string.IsNullOrWhiteSpace(r.CoverLetterDraft))
            return (null, "fitSummary and coverLetterDraft must not be empty.");
        if (r.InterviewQuestions.Count is < 3 or > 5) return (null, "interviewQuestions must contain 3 to 5 items.");
        return (r, null);
    }

    /// <summary>If an array/object field arrived as a string holding valid JSON of the right kind, replace it by the parsed value (once).</summary>
    private static JsonNode? Unwrap(JsonObject parent, string field, JsonNode node, Kind kind)
    {
        if (kind == Kind.Text || node is not JsonValue v || v.GetValueKind() != JsonValueKind.String) return node;
        try
        {
            var inner = JsonNode.Parse(v.GetValue<string>());
            if ((kind == Kind.Array && inner is JsonArray) || (kind == Kind.Object && inner is JsonObject)) { parent[field] = inner; return inner; }
        }
        catch (JsonException) { /* not JSON: caller reports "must be an array, not a string" */ }
        return node;
    }
}

/// <summary>Cheap honesty check: technology names in the letter/strengths that the CV never mentions. Warning level, not a proof.</summary>
public static class ClaimChecker
{
    // shortcut: only terms from AgentOptions.TechTerms are found (no synonyms/soft skills); extend the list when it misses something.
    public static List<UnverifiedClaim> Check(AgentReport report, string cvText, string jobText, IEnumerable<string> terms)
    {
        var cv = TextFold.Fold(cvText);
        var job = TextFold.Fold(jobText);
        var where = new (string Name, string Text)[]
        {
            ("coverLetterDraft", TextFold.Fold(report.CoverLetterDraft)),
            ("strengths", TextFold.Fold(string.Join("\n", report.Strengths.Select(s => s.Claim + " " + s.CvEvidence)))),
        };
        var found = new List<UnverifiedClaim>();
        foreach (var entry in terms)
        {
            var aliases = entry.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (aliases.Any(a => Has(cv, a))) continue;
            foreach (var (name, text) in where)
                if (aliases.Any(a => Has(text, a)))
                    found.Add(new UnverifiedClaim(aliases[0], name, aliases.Any(a => Has(job, a))));
        }
        return found;
    }

    public static bool Has(string foldedText, string term) =>
        Regex.IsMatch(foldedText, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(TextFold.Fold(term))}(?![\p{{L}}\p{{N}}])");
}
