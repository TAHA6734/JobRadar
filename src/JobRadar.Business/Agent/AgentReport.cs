using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using JobRadar.Business.Filtering;

namespace JobRadar.Business.Agent;

public record Strength(string Claim, string CvEvidence);
public record Gap(string Skill, string LearningTip);
public record CompanyBrief(string Text, List<string> Sources);
/// <summary>Asserted = written as done/ongoing work (first-person action verb in the same sentence) or an invented duration; stronger than the soft InJobPosting hint.</summary>
public record UnverifiedClaim(string Term, string Where, bool InJobPosting, bool Asserted = false);

public record AgentReport(
    string FitSummary, List<Strength> Strengths, List<Gap> Gaps, CompanyBrief CompanyBrief,
    string CoverLetterDraft, List<string> InterviewQuestions, List<UnverifiedClaim>? UnverifiedClaims = null)
{
    public const string NoSources = "Kaynak bulunamadı.";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.Never };

    /// <summary>
    /// Input schema of save_report: everything except the cover letter. Short fields first, long strings last: a long string followed by more
    /// fields is where the model used to run on into the next field (live runs #2, #4, #5).
    /// </summary>
    public const string Schema = """
    {"type":"object","additionalProperties":false,
     "required":["strengths","gaps","interviewQuestions","companyBrief","fitSummary"],
     "properties":{
      "strengths":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["claim","cvEvidence"],
        "properties":{"claim":{"type":"string"},"cvEvidence":{"type":"string","description":"Concrete evidence quoted or paraphrased from the CV."}}}},
      "gaps":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["skill","learningTip"],
        "properties":{"skill":{"type":"string"},"learningTip":{"type":"string","description":"One short learning suggestion."}}}},
      "interviewQuestions":{"type":"array","items":{"type":"string"},"description":"3 to 5 questions."},
      "companyBrief":{"type":"object","additionalProperties":false,"required":["text","sources"],
        "properties":{"text":{"type":"string","description":"Only facts from web search results; 'Kaynak bulunamadı.' if there are none."},
                      "sources":{"type":"array","items":{"type":"string"},"description":"URLs returned by search_company."}}},
      "fitSummary":{"type":"string","description":"2-4 sentences: how well the candidate fits this posting."}}}
    """;

    /// <summary>Input schema of save_cover_letter: one string field.</summary>
    public const string CoverLetterSchema = """
    {"type":"object","additionalProperties":false,"required":["coverLetterDraft"],
     "properties":{"coverLetterDraft":{"type":"string","description":"Turkish if the posting is Turkish, else English. Use [E-POSTA] and [TELEFON] placeholders; end with the signature placeholder [AD SOYAD]. Only the letter text."}}}
    """;

    private static readonly JsonSerializerOptions Raw = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private enum Kind { Text, Array, Object }

    // Field name -> expected JSON kind + the shape shown to the model in error messages.
    private static readonly (string Field, Kind Kind, string Shape)[] Fields =
    [
        ("strengths", Kind.Array, """[{"claim":"...","cvEvidence":"..."}]"""),
        ("gaps", Kind.Array, """[{"skill":"...","learningTip":"..."}]"""),
        ("interviewQuestions", Kind.Array, """["question 1","question 2","question 3"] (3 to 5 strings)"""),
        ("companyBrief", Kind.Object, """{"text":"...","sources":["https://..."]}"""),
        ("fitSummary", Kind.Text, "a plain text string"),
    ];

    // Seen live (claude-haiku-5-5, strict on): valid JSON, but a string runs on into other fields, e.g. `[AD SOYAD]","interviewQuestions":["...`
    // or `</coverLetterDraft><interviewQuestions>`. Never auto-cut: reject and let the model rewrite.
    private const string FieldNames = "fitSummary|strengths|gaps|companyBrief|coverLetterDraft|interviewQuestions|unverifiedClaims|claim|cvEvidence|skill|learningTip|sources";
    private static readonly Regex Leak = new($$"""\"({{FieldNames}})\"\s*:|</?\s*({{FieldNames}})\s*>""", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static (string Path, string Match, string Name)? FindLeak(JsonNode? node, string path) => node switch
    {
        JsonObject o => o.Select(p => FindLeak(p.Value, path == "" ? p.Key : path + "." + p.Key)).FirstOrDefault(r => r is not null),
        JsonArray a => a.Select((n, i) => FindLeak(n, $"{path}[{i}]")).FirstOrDefault(r => r is not null),
        JsonValue v when v.GetValueKind() == JsonValueKind.String => LeakIn(v.GetValue<string>(), path),
        _ => null,
    };

    // Prefers a leaked name that is NOT the field's own ("...</coverLetterDraft><interviewQuestions>" is about interviewQuestions).
    private static (string Path, string Match, string Name)? LeakIn(string text, string path)
    {
        var own = path.Split('.', '[')[0];
        var hits = Leak.Matches(text).Select(m => (m.Value, Name: m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)).ToList();
        if (hits.Count == 0) return null;
        var pick = hits.FirstOrDefault(h => !h.Name.Equals(own, StringComparison.OrdinalIgnoreCase));
        if (pick.Value is null) pick = hits[0];
        return (path, pick.Value, pick.Name);
    }

    // Leaked field name -> (what it holds, where it belongs). Names the right target so the model can fix it in one retry.
    private static readonly Dictionary<string, (string What, string Where)> Homes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["interviewQuestions"] = ("Mülakat sorularını", "save_report'un interviewQuestions dizisine"),
        ["strengths"] = ("Güçlü yanları", "save_report'un strengths dizisine"),
        ["gaps"] = ("Eksik becerileri", "save_report'un gaps dizisine"),
        ["companyBrief"] = ("Şirket özetini", "save_report'un companyBrief nesnesine"),
        ["fitSummary"] = ("Uyum özetini", "save_report'un fitSummary alanına"),
        ["coverLetterDraft"] = ("Ön yazıyı", "save_cover_letter'ın coverLetterDraft alanına"),
    };

    private static string LeakMessage((string Path, string Match, string Name) leak, string tool)
    {
        var home = Homes.TryGetValue(leak.Name, out var h) ? $" {h.What} {h.Where} koy." : "";
        var retry = $"Alanı yeniden yaz ve {tool} aracını tekrar çağır; alan adı, JSON ya da etiket yazma.";
        return leak.Path.StartsWith("coverLetterDraft")
            ? $"coverLetterDraft yalnızca ön yazı metnini içermeli, [AD SOYAD] ile bitmeli; içinde başka bir alan geçiyor ({leak.Match}).{home} {retry}"
            : $"'{leak.Path}' yalnızca kendi içeriğini taşımalı; içinde başka bir alan geçiyor ({leak.Match}).{home} {retry}";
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
        if (root.ContainsKey("coverLetterDraft"))
            return (null, "save_report must not contain coverLetterDraft. Remove it, save the report, then put the letter in save_cover_letter's coverLetterDraft.");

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

        if (FindLeak(root, "") is { } leak) return (null, LeakMessage(leak, "save_report"));

        root["coverLetterDraft"] = ""; // filled by save_cover_letter
        AgentReport? r;
        try { r = root.Deserialize<AgentReport>(Json); }
        catch (JsonException e)
        {
            var field = Fields.FirstOrDefault(f => (e.Path ?? "").StartsWith("$." + f.Field));
            return (null, $"Field '{(e.Path ?? "$").TrimStart('$', '.')}' has the wrong type or shape." + (field.Field is null ? "" : $" Expected {field.Field}: {field.Shape}"));
        }
        if (r is null || string.IsNullOrWhiteSpace(r.FitSummary)) return (null, "fitSummary must not be empty.");
        if (r.InterviewQuestions.Count is < 3 or > 5) return (null, "interviewQuestions must contain 3 to 5 items.");
        return (r, null);
    }

    /// <summary>Parses save_cover_letter input: one non-empty string that holds only the letter.</summary>
    public static (string? Letter, string? Error) ParseCoverLetter(string json)
    {
        JsonObject? root;
        try { root = JsonNode.Parse(json) as JsonObject; }
        catch (JsonException e) { return (null, "save_cover_letter input is not valid JSON: " + e.Message.Split('|')[0].Trim()); }
        if (root is null) return (null, "save_cover_letter input must be a JSON object with coverLetterDraft.");
        if (root.Any(p => p.Key != "coverLetterDraft"))
            return (null, "save_cover_letter takes only coverLetterDraft (a plain text string). The report fields belong in save_report.");
        if (root["coverLetterDraft"] is not JsonValue v || v.GetValueKind() != JsonValueKind.String)
            return (null, $"coverLetterDraft must be a plain text string, not {Describe(root["coverLetterDraft"])}.");
        if (FindLeak(root, "") is { } leak) return (null, LeakMessage(leak, "save_cover_letter"));
        var letter = v.GetValue<string>();
        return string.IsNullOrWhiteSpace(letter) ? (null, "coverLetterDraft must not be empty.") : (letter, null);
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
    public static List<UnverifiedClaim> Check(AgentReport report, string cvText, string jobText, IEnumerable<string> terms, IEnumerable<string>? verbs = null)
    {
        var cv = TextFold.Fold(cvText);
        var job = TextFold.Fold(jobText);
        var verbRx = new Regex(@"(?<![\p{L}\p{N}])(?:" + string.Join("|", (verbs ?? new AgentOptions().ClaimVerbs).Select(v => Regex.Escape(TextFold.Fold(v)))) + @")(?![\p{L}\p{N}])", RegexOptions.CultureInvariant);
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
                {
                    var asserted = SentenceRx.Split(text).Any(s => aliases.Any(a => Has(s, a)) && !SoftenerRx.IsMatch(s) && verbRx.IsMatch(s));
                    found.Add(new UnverifiedClaim(aliases[0], name, aliases.Any(a => Has(job, a)), asserted));
                }
        }
        // Invented durations ("son bir yıldır", "2 yıllık deneyim"): flagged unless the same count+unit is in the CV. Date ranges never match (no count + unit).
        foreach (var (name, text) in where)
            foreach (var m in DurationRx.Matches(text).DistinctBy(m => m.Value))
                if (!Regex.IsMatch(cv, @"(?<![\p{L}\p{N}])" + Regex.Escape(m.Groups["core"].Value)))
                    found.Add(new UnverifiedClaim(m.Value, name, false, true));
        return found;
    }

    private static readonly Regex SentenceRx = new(@"[.!?\n]+", RegexOptions.Compiled);
    // "no experience / want to learn" context: the honest way to mention a missing skill.
    private static readonly Regex SoftenerRx = new(@"deneyimim (?:yok|bulunmuyor)|ogrenmek isterim|henuz", RegexOptions.Compiled);
    private const string Num = @"\d+|bir|iki|uc|dort|bes|alti|yedi|sekiz|dokuz|on|yirmi";
    private static readonly Regex DurationRx = new(
        @"(?<![\p{L}\p{N}])(?:son\s+)?(?<core>(?:" + Num + @")\s+(?:yil|ay))(?:lik|dir)?(?:\s+deneyim)?(?![\p{L}\p{N}])", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public static bool Has(string foldedText, string term) =>
        Regex.IsMatch(foldedText, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(TextFold.Fold(term))}(?![\p{{L}}\p{{N}}])");
}
