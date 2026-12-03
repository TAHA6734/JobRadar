using System.Text;
using System.Text.RegularExpressions;
using JobRadar.Business.Llm;
using JobRadar.Entity;

namespace JobRadar.Business.Classification;

public partial class PromptBuilder(LlmOptions options)
{
    [GeneratedRegex(@"^classifier\.(v\d+)\.md$", RegexOptions.IgnoreCase)]
    private static partial Regex FileNameRegex();

    [GeneratedRegex(@"<\s*/?\s*job_posting[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex TagRegex();

    public string PromptVersion
    {
        get
        {
            var m = FileNameRegex().Match(options.PromptFile);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant()
                : throw new InvalidOperationException($"Llm:PromptFile '{options.PromptFile}' must look like classifier.v1.md");
        }
    }

    public string BuildSystem(string? template = null)
    {
        template ??= File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "prompts", options.PromptFile));
        return template
            .Replace("{{candidate_profile}}", options.CandidateProfile)
            .Replace("{{categories}}", string.Join(", ", JobCategories.For(PromptVersion)));
    }

    /// <summary>The posting is untrusted: fixed delimiters, any look-alike tag inside the data is removed, description is truncated.</summary>
    public (string User, bool HadDescription) BuildUser(JobPosting job)
    {
        var hadDescription = !string.IsNullOrWhiteSpace(job.Description);
        var sb = new StringBuilder("<job_posting>\n");
        sb.Append("Title: ").AppendLine(Clean(job.Title));
        sb.Append("Company: ").AppendLine(Clean(job.Company ?? "(unknown)"));
        sb.Append("Location: ").AppendLine(Clean(job.Location));
        if (hadDescription)
        {
            var d = job.Description!.Trim();
            if (d.Length > options.MaxDescriptionChars) d = d[..options.MaxDescriptionChars];
            sb.Append("Description:\n").AppendLine(Clean(d));
        }
        else sb.AppendLine("Description: (not available)");
        sb.Append("</job_posting>");
        return (sb.ToString(), hadDescription);
    }

    private static string Clean(string s) => TagRegex().Replace(s, "[tag removed]");
}
