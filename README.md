# JobRadar

A system that collects new-grad, junior and internship software jobs in Turkey from LinkedIn alert e-mails (Gmail API) and JSearch, filters and classifies them with rules plus an LLM, measures that classification against hand-labeled data, and runs an agent that prepares an application report for a single posting.

![JobRadar demo](docs/images/demo.gif)

The dashboard UI is in Turkish (this is a personal tool for the Turkish market); code, comments and this README are in English.

| Dashboard | Agent report |
|---|---|
| ![Dashboard](docs/images/dashboard.png) | ![Agent report](docs/images/agent-report.png) |

## Why: workflow vs agent

Only one step in the system is an agent. Everything else is a deterministic workflow.

| Step | Shape | Why |
|---|---|---|
| Collect (Gmail, JSearch), dedup, rule filter, classify | Workflow | Fixed order, bounded cost, every step unit-testable, and the classifier can be scored against labels |
| "How do I apply to this posting?" | Agent (tool-use loop) | Open-ended: which facts to look up and in what order depends on the posting, so a fixed pipeline would be either too shallow or too wasteful |

The classifier makes one structured-output call per job with a fixed schema. The agent decides for itself when to read the posting, the CV or the web, and when to stop, inside hard limits (see [The agent](#the-agent)). The agent only drafts; it has no tool that can send anything.

## Architecture

```mermaid
flowchart LR
    G[Gmail<br/>LinkedIn alerts, read-only] --> W
    J[JSearch API<br/>1 run/day] --> W
    subgraph W[Worker: scheduled workflow]
        C[Collectors] --> D[Dedup<br/>CanonicalKey] --> F[Rule filter<br/>appsettings Filter] --> L[LLM classifier<br/>structured JSON]
    end
    L --> DB[(SQL Server<br/>JobRadarDb)]
    DB --> API[ASP.NET Core API]
    API --> UI[React dashboard]
    UI -- "assist button" --> API
    API -- "AgentRuns: Pending" --> DB
    DB --> AW[AgentRunWorker<br/>claims run atomically]
    AW --> T{{Tools}}
    T --- t1[get_job_detail]
    T --- t2[read_cv]
    T --- t3[search_company]
    T --- t4[save_report]
    T --- t5[save_cover_letter]
    AW -- "AgentRuns / AgentSteps trace" --> DB
```

- The API never sees the LLM key: it only inserts a `Pending` run; the Worker executes it.
- `CanonicalKey` (unique): `li:{id}` when a LinkedIn job id is known (from an alert e-mail, or from a JSearch URL of the form `linkedin.com/jobs/view/...`), otherwise `js:{ExternalId}`. A duplicate enriches the existing row (fills empty fields, keeps the oldest `PostedAt`, records `SeenInSources`) and never overwrites it.
- Rule filter results are stored on the row (`Passed`/`Rejected`, reason in Turkish), not deleted. Human overrides and labels are never touched by ingest or `reprocess`.

Projects (simplified N-Tier, .NET 10):

- `JobRadar.Entity`: entities and enums
- `JobRadar.DataAccess`: EF Core `DbContext` and migrations
- `JobRadar.Business`: collectors, dedup, filter, `ILlmClient`, classifier, eval, agent loop and tools
- `JobRadar.Worker`: `BackgroundService`s and the CLI commands
- `JobRadar.API`: minimal API for the dashboard
- `jobradar-web`: React + Vite + Tailwind CSS v4 dashboard

## Evaluation

Source: [`docs/eval/eval-2026-12-04.md`](docs/eval/eval-2026-12-04.md). Ground truth is **n = 55** jobs labeled by hand (blind: the labeling screen never shows LLM output). Model `claude-haiku-5-5`, prompt `v2`. Positive class = "suitable for a new grad / intern".

| Method | TP | FP | FN | TN | Precision | Recall | F1 |
|---|---|---|---|---|---|---|---|
| Rule filter (Passed = suitable) | 18 | 14 | 0 | 23 | 0.562 | 1.000 | 0.720 |
| LLM | 17 | 8 | 1 | 29 | 0.680 | 0.944 | 0.791 |
| Rule + LLM (both say suitable) | 17 | 8 | 1 | 29 | 0.680 | 0.944 | 0.791 |

- **The rule filter saves LLM calls without losing a positive.** It rejects 23 of 55 jobs (42%) with 0 false negatives, so those jobs never reach the LLM. (This is also why "Rule + LLM" equals "LLM" here: the rules never reject a job the LLM would have kept.)
- **Prompt v1 → v2** (14 jobs classified by both, same labels): recall 0.692 → 0.923, F1 0.818 → 0.960, precision 1.000 in both. 3 verdicts flipped from wrong to right, 0 from right to wrong. v2 mainly changed how missing information is handled: with no description and no seniority marker in the title it leans to "suitable" and states the uncertainty, and the output carries a `confidence` field.
- **The main finding is that the bottleneck is the data, not the prompt.**

  | Subset | n | LLM precision | LLM recall | LLM F1 |
  |---|---|---|---|---|
  | With description | 27 | 1.000 | 1.000 | 1.000 |
  | Without description (title and company only) | 28 | 0.556 | 0.909 | 0.690 |

  Without a description the LLM (F1 0.690) is no better than the rule filter on the same subset (F1 0.710). LinkedIn alert e-mails carry only title, company and location, so many jobs arrive without a description (28 of the 55 labeled jobs). Further prompt work cannot recover text that is not there; fetching the description is the real fix.
- Other metrics in the report: `isSoftwareRole` precision 1.000, recall 0.936 (n = 55); category accuracy 0.618 (n = 55), mostly confusion between "Genel Yazılım" and specific categories.
- Label audit: before the n=42 report, I re-checked every label against the written labeling rules and corrected 6 of 42 (mostly non-software jobs that had been given a category but not marked as non-software). The labeling UI now has an explicit software / non-software switch to prevent this.

**Limit of the eval:** n is small (the described subset has only 7 positives), so the 1.000 scores are not evidence of a perfect classifier, and confidence intervals would be wide. Treat the numbers as directional.

## The agent

The Application Assistant takes one posting and produces: fit summary, strengths (each with CV evidence), gaps with learning tips, interview questions, a company brief, and a cover-letter draft. Model `claude-haiku-5-5`, `effort: low`, manual tool-use loop through the official `Anthropic` SDK behind a provider-agnostic `IAgentModel`.

Tools:

| Tool | Purpose |
|---|---|
| `get_job_detail` | The posting and the stored classification (only the run's own job id is allowed) |
| `read_cv` | The candidate's CV, the only source of facts about the candidate |
| `search_company` | Web search (Anthropic server tool) in a separate call that receives only the query |
| `save_report` | Analysis: strengths, gaps, interview questions, company brief, fit summary. Does not end the run |
| `save_cover_letter` | Only the letter text. Ends the run |

Limits (config section `Agent`, [`appsettings.json`](src/JobRadar.Worker/appsettings.json)):

- `MaxSteps` = 10 model turns, `MaxRunSeconds` = 120
- `MaxWebSearches` = 3 per run (at most 2 per `search_company` call), counted from the API's real `web_search_requests`
- `MonthlyBudgetUsd` = 1, checked before every step; exceeded → run fails with a Turkish error
- `MaxOutputTokens` = 16000 per turn; `MaxInvalidReports` = 3 failed saves per save tool end the run
- If `save_report` succeeded but the run then fails, the analysis is still stored and the letter is left empty

**Trace:** every run is a row in `AgentRuns` (status, prompt version, cost, search count, report JSON); every model turn and tool call is a row in `AgentSteps`. The dashboard shows the steps while the run is in progress.

**ClaimChecker** is a cheap honesty check on the final letter and strengths. It flags technology names (list `Agent:TechTerms`) that the CV never mentions, and invented durations such as "son bir yıldır" or "2 yıllık" that are not in the CV. A claim is *asserted* (strong, red in the UI) when the term shares a sentence with a first-person action verb ("geliştirdim", "kullanıyorum", "başladım"...) and no "no experience / want to learn" phrasing; otherwise it is a soft warning, softer still if the posting itself mentions the term. It is a warning, not proof.

## What broke in live testing

All of these were found by running the agent against real postings, not by unit tests.

| # | What broke | Fix |
|---|---|---|
| 1 | Run hit `max_tokens` mid-turn (thinking plus the report) | Output limit raised to 16000, `effort: low`, one retry of the same step with 2x the limit (both attempts billed and traced), a second cut fails the run |
| 2 | Array/object fields of `save_report` arrived as strings | Strict tool use, tolerant parsing (a JSON string holding the right kind is parsed once), error messages that name the field and the expected shape, and the run stops after 3 invalid saves |
| 3 | A search that hit `max_uses_exceeded` discarded the results that did arrive, and the limit counted calls, not searches | Keep partial results (error only if nothing arrived), pass the remaining allowance as `max_uses`, count and price from `usage.server_tool_use.web_search_requests` |
| 4 | With one big input, a long string ran on into the next field. Strict mode guarantees structure, not string contents | Reject (no auto-cut) any string that contains another field's JSON key or a tag, and split the output into `save_report` + `save_cover_letter` |
| 5 | The cover letter invented claims: a gap's learning tip written as work already done ("... kurarak kapatmaya başladım"), and a made-up duration ("son bir yıldır ...") | Prompt `agent.v3` (only CV facts, no ongoing-action claims, a missing skill only as "henüz deneyimim yok"), plus the *asserted* warning in ClaimChecker |

**Lesson: validate LLM output at the content level, not just against the schema.** A schema-valid response can still contain a leaked field, a fabricated fact or a truncated answer.

## Cost

- Model: `claude-haiku-5-5` for both classifier and agent. Price in config: $0.10 / $0.50 per million input / output tokens; web search is $0.01 per request on top.
- Caps: classifier `Llm:MonthlyBudgetUsd` = 2 and `Llm:MaxJobsPerRun` = 30; agent `Agent:MonthlyBudgetUsd` = 1. The two budgets are separate. Every LLM call is logged (model, input/output tokens, estimated cost) in `LlmCalls` / `AgentRuns`.
- Measured agent runs (`AgentRuns`, 9 recorded runs): completed runs cost $0.016 to $0.028 each (6 runs), failed runs $0.017 to $0.036 (3 runs).
- Month to date, as of 2026-12-04: classifier $0.0285 (71 calls), agent $0.2012. Both are far below their caps.
- JSearch free tier is 200 requests/month; the collector runs at most once per 24 h with 6 queries.

## Safety and privacy

- The agent cannot submit applications or send e-mail: no tool for it exists, and the prompt forbids claiming it.
- `search_company` queries are checked in code: a query containing the candidate's name is rejected. The search itself runs in a separate call that receives only the query, never the CV or the posting.
- Job text, CV and web results are untrusted data, wrapped in `<job_posting>`, `<candidate_cv>`, `<web_results>` blocks with look-alike tags stripped. Instructions found inside them are ignored silently. Unknown tool names return an error.
- `companyBrief` rests on web results only: URLs the search did not return are dropped, and with no sources the text is forced to "Kaynak bulunamadı."
- Secrets only via `dotnet user-secrets`, never in `appsettings.json`. The CV and the OAuth files live outside the repo. Gmail scope is `gmail.readonly`.

## Run it locally

Prerequisites: .NET 10 SDK, SQL Server Express (instance `.\SQLEXPRESS02`, database `JobRadarDb`, Windows authentication; change the connection string in the appsettings if yours differs), Node.js, a Google Cloud OAuth client (desktop app) for Gmail, a RapidAPI JSearch key, an Anthropic API key. The helper scripts are Windows PowerShell.

Secret names (set values with `dotnet user-secrets set "<name>" "<value>" --project src/JobRadar.Worker`):

| Name | Used for |
|---|---|
| `JSearch:ApiKey` | JSearch (RapidAPI) |
| `Gmail:CredentialsPath` | Path to the OAuth client JSON (keep it outside the repo) |
| `Gmail:TokenDirectory` | Folder for the OAuth token (outside the repo) |
| `Llm:ApiKey` | Anthropic key for classifier and agent |
| `Agent:CvPath` | Path to your `cv.md` (outside the repo, no contact details) |
| `Agent:CandidateName` | Optional; default is the first `# ` heading of `cv.md` |

```powershell
# 1. Database
dotnet ef database update --project src/JobRadar.DataAccess --startup-project src/JobRadar.Worker

# 2. Gmail login (opens a browser once)
dotnet run --project src/JobRadar.Worker -- gmail-login

# 3. Start Worker, API and dashboard in three windows (checks SQL Server and Gmail token age first)
.\start.ps1      # dashboard http://localhost:5173, API http://localhost:5138
.\stop.ps1       # stop them again
```

While the Google OAuth app is in Testing mode the token expires after 7 days; the dashboard shows a "Gmail girişi gerekli" banner and `start.ps1` warns when the token is older than 6 days. Re-run `gmail-login`.

Without `Llm:ApiKey` the Worker still collects and filters; classification and the agent are disabled. Run `cd jobradar-web && npm install` once before the first `start.ps1`.

CLI commands (run from the repo root, `dotnet run --project src/JobRadar.Worker -- <command>`):

| Command | What it does |
|---|---|
| `gmail-login` | Interactive Gmail OAuth |
| `reprocess [--dry-run]` | Backfill canonical keys, merge duplicates, re-apply the filter (run after changing `Filter` in appsettings) |
| `classify [--limit N] [--dry-run]` | Classify pending jobs |
| `eval [--baseline v1]` | Score the classifier against your labels, write `docs/eval/eval-YYYY-MM-DD.md` |
| `assist --job N [--dry-run]` | Run the agent for job N from the terminal (`--dry-run`: no LLM call, nothing saved) |

Labels for the eval are created on the dashboard's labeling screen. Tests: `dotnet test` (181 tests, no real API calls: `tests/fixtures/` holds a JSearch sample and anonymized e-mail samples).

## Limitations and next steps

- Jobs without a description are classified from title and company only; see the eval for how much worse that is.
- The eval set is small (n = 55).
- ClaimChecker only knows the technology terms in its list and the duration patterns it matches; it will miss other fabricated claims.
- Scripts and the setup guide are Windows-focused; the .NET and web code are not.
- Possible next steps: notifications, an eval set for the agent's reports, fetching the full description from the posting URL.

## Tech stack

.NET 10, ASP.NET Core minimal API, EF Core, SQL Server, `Google.Apis.Gmail.v1`, official `Anthropic` .NET SDK (structured outputs, tool use, server web search), React 19, Vite, Tailwind CSS v4, xUnit.

## License

[MIT](LICENSE)
