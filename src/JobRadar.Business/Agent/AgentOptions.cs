namespace JobRadar.Business.Agent;

public class AgentOptions
{
    public const string Section = "Agent";

    public string Model { get; set; } = "claude-haiku-5-5";
    /// <summary>USD per million tokens (Haiku 5.5 list price, prompts up to 100K tokens).</summary>
    public decimal InputPricePerMTok { get; set; } = 0.10m;
    public decimal OutputPricePerMTok { get; set; } = 0.50m;
    /// <summary>Anthropic list price: $10 per 1000 searches, on top of the tokens (results are billed as input).</summary>
    public decimal WebSearchPricePerRequest { get; set; } = 0.01m;

    /// <summary>Separate from the classifier budget (Llm:MonthlyBudgetUsd).</summary>
    public decimal MonthlyBudgetUsd { get; set; } = 1m;
    public int MaxSteps { get; set; } = 10;
    public int MaxRunSeconds { get; set; } = 120;
    /// <summary>Per model turn, thinking included (the report alone is ~2-3K tokens). A max_tokens stop is retried once with <see cref="RetryOutputTokens"/>.</summary>
    public int MaxOutputTokens { get; set; } = 16000;
    public int RetryOutputTokens => Math.Min(MaxOutputTokens * 2, 64000);
    /// <summary>Thinking depth (output_config.effort): low | medium | high. Haiku 5.5 has no budget_tokens (400); effort is the control. Default medium for Haiku 5.5, we use low to keep thinking small.</summary>
    public string Effort { get; set; } = "low";
    /// <summary>Searches per run, counted from the API's real web_search_requests (not from search_company calls).</summary>
    public int MaxWebSearches { get; set; } = 3;
    /// <summary>Upper bound of searches inside ONE search_company call (each costs $0.01 + result tokens).</summary>
    public int MaxSearchesPerCall { get; set; } = 2;
    /// <summary>Failed save_report attempts before the run is stopped (each attempt costs a full report of output tokens).</summary>
    public int MaxInvalidReports { get; set; } = 3;
    public int MaxDescriptionChars { get; set; } = 6000;
    public int PollSeconds { get; set; } = 10;
    /// <summary>File name under prompts/; version = the "vN" token.</summary>
    public string PromptFile { get; set; } = "agent.v3.md";

    /// <summary>From user-secrets: path of cv.md (outside the repo, no contact details).</summary>
    public string CvPath { get; set; } = "";
    /// <summary>Optional user-secret. Default: first "# " heading of cv.md. Used to block it from web search queries.</summary>
    public string CandidateName { get; set; } = "";

    /// <summary>Technologies checked for unverifiable claims; "a|b" = aliases of one term. Override in appsettings.</summary>
    public List<string> TechTerms { get; set; } =
    [
        "C#", ".NET|dotnet", "ASP.NET", "Entity Framework|EF Core", "SQL Server|MSSQL", "PostgreSQL|Postgres", "MySQL", "MongoDB", "Redis",
        "React", "Angular", "Vue", "TypeScript", "JavaScript", "Node.js|NodeJS", "Next.js", "Tailwind",
        "Java", "Spring", "Kotlin", "Swift", "Python", "Django", "Flask", "FastAPI", "Golang", "Rust", "C++", "PHP", "Laravel", "Ruby",
        "Docker", "Kubernetes|k8s", "Azure", "AWS", "GCP|Google Cloud", "Terraform", "CI/CD", "Jenkins", "GitHub Actions", "Linux",
        "Claude API|Anthropic API", "Kafka", "RabbitMQ", "gRPC", "GraphQL", "REST API|RESTful","Microservices|Mikroservis",
        "TensorFlow", "PyTorch", "Pandas", "Spark", "Airflow", "Power BI", "LLM", "RAG",
        "Unity", "Unreal", "Flutter", "Android", "iOS",
    ];

    /// <summary>First-person action verbs: a missing technology in the same sentence is written as done/ongoing work (strong warning). Folded matching, whole words.</summary>
    public List<string> ClaimVerbs { get; set; } =
    [
        "geliştirdim", "geliştiriyorum", "kurdum", "kuruyorum", "kullandım", "kullanıyorum", "başladım", "başlıyorum", "çalışıyorum", "çalıştım",
        "öğreniyorum", "yazdım", "yazıyorum", "uyguladım", "uyguluyorum", "entegre ettim", "entegre ediyorum", "tasarladım", "inşa ettim", "deneyimledim", "ürettim",
    ];
}
