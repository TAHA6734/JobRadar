# JobRadar — CLAUDE.md

## Project goal
A personal system that finds new-grad / junior software job postings in Turkey,
evaluates them with an LLM, and helps prepare applications.
Showcase project: it must demonstrate deliberate AI engineering
(workflow vs agent, structured outputs, tool use, evals, cost tracking).

## Architecture
- WORKFLOW (deterministic, scheduled):
  Collectors (Gmail LinkedIn alerts + JSearch API) → dedup → rule filter
  → LLM classifier (structured JSON) → SQL Server → notify
- AGENT (on demand, for high-score jobs): "Application Assistant"
  tools: get_job_detail, search_company, read_my_cv, save_report
  output: fit analysis, missing skills, tailored cover letter draft.
  The agent NEVER submits applications; it only drafts.

## Tech stack
- Backend: .NET 10, simplified N-Tier
  JobRadar.Entity / JobRadar.DataAccess (EF Core) / JobRadar.Business /
  JobRadar.Worker (BackgroundService) / JobRadar.API
- DB: SQL Server, instance `.\SQLEXPRESS02`, database `JobRadarDb`
- Frontend: React + Vite + Tailwind CSS v4 (folder: jobradar-web)
- LLM: provider-agnostic `ILlmClient` (Claude API first; Gemini/Ollama possible)

## Data sources & limits
- JSearch (RapidAPI): FREE tier = 200 requests/month
  → run ONCE per day, max 6 queries, date_posted=3days. Never loop/paginate.
- JSearch data quirks: `job_country` is unreliable (shows "US" for Istanbul) → use `job_location`;
  `job_uid` equals the LinkedIn job id only for LinkedIn-published jobs → for dedup use the id parsed from `ExternalUrl` (CanonicalKey).
- Gmail: LinkedIn alert emails, every 3h, scope gmail.readonly only.
  OAuth credentials file lives OUTSIDE the repo: C:\Users\ttaha\secrets\jobradar\credentials.json
  (path read from user-secrets). Testing-mode tokens expire after 7 days → handle gracefully.
- Sample API response for development/tests: tests/fixtures/jsearch_sample.json
  → use it instead of calling the real API whenever possible.

## Conventions
- UI texts and user-facing error messages in Turkish; code, comments, commits in English
- Secrets ONLY via `dotnet user-secrets` (never appsettings.json)
- Never commit credentials.json, token files, or API keys
- Prompts live in `/prompts` as versioned text files, not hardcoded strings
- Every LLM call logs model, input/output tokens, estimated cost
- Small, focused commits; one phase at a time
- After changing `Filter` rules in appsettings, run `-- reprocess` to re-apply them to existing rows

## Phases
1. Solution skeleton + Entity/DataAccess + JSearchCollector + Worker → jobs saved to DB
2. GmailCollector + LinkedIn alert email parser (+ unit tests with sample emails)
3. Cross-source dedup + rule-based filter + `reprocess`
   - CanonicalKey (unique): LinkedIn id → `li:{id}` (LinkedInEmail, or JSearch with a linkedin.com/jobs/view URL), else `js:{ExternalId}`.
     Existing row is enriched (fill empty fields, oldest PostedAt, SeenInSources, LastSeenAt), never overwritten.
   - Filter rules live in appsettings `Filter` (not in code). Rows are marked, never deleted:
     FilterStatus (Pending/Passed/Rejected), FilterReason (Turkish), IsInternship. No location filter.
     Title blacklist; years-of-experience rule (MinYearsToReject=2) skipped by title/description whitelist or a "0-N years" range.
   - `dotnet run --project src/JobRadar.Worker -- reprocess [--dry-run]`: backfill keys, merge duplicates, re-apply filter.
4. LLM classifier (isNewGradFriendly, category, fitScore, summary, reasoning)
   + labeled eval set (precision/recall/F1 report)
   categories (v2 prompt, 9; labeling keys 1-9): Backend/.NET, Frontend, Full-stack, AI/ML, Data, Cloud/DevOps, Game, Embedded, Genel Yazılım
   (prompt v1 used 7 incl. "Other"; frozen as JobCategories.V1). Non-software postings: separate flag isSoftwareRole, not a category.
5. API + React dashboard (list, filter, status: Yeni/İlgileniyorum/Başvurdum/Elendi)
6. Application Assistant agent (tool-use loop)
7. Notifications, README with architecture diagram, demo GIF

## Workflow rules for Claude Code
- Always start in plan mode; wait for approval before writing code
- Work only on the current phase
- After each phase: build passes, explain how to run/test, suggest commit message
## Phase 5 notes (API + dashboard)
- Effective filter = `FilterOverride ?? FilterStatus`. `FilterOverride*` and the human label (`HumanIsNewGradFriendly` + `HumanCategory`, both required = "fully labeled") are NEVER written by ingest/reprocess; `JobMerger.MergeDuplicate` carries them over.
- UI wording: filter = Uygun / Filtrelendi / Bekliyor; "Elendi" is only an application Status. Overrides: "Elle geçirildi" / "Elle filtrelendi".
- Run: `dotnet ef database update --project src/JobRadar.DataAccess --startup-project src/JobRadar.Worker`, then
  `dotnet run --project src/JobRadar.API` (http://localhost:5138) and `cd jobradar-web && npm install && npm run dev` (http://localhost:5173, proxies /api).

## Phase 4 notes (LLM classifier + eval)
- `ILlmClient` (provider-agnostic) with `AnthropicLlmClient` (official `Anthropic` NuGet SDK, structured outputs via `output_config.format`; no forced tool_choice, newer models reject it). Model/prices/budget in appsettings `Llm`; key only via `dotnet user-secrets set "Llm:ApiKey" ... --project src/JobRadar.Worker`.
- Prompt: `prompts/classifier.v1.md` (version = file name token). Results in `JobClassifications` (unique JobId+Model+PromptVersion = cache), every attempt in `LlmCalls` (cost). Job text is untrusted: fixed `<job_posting>` block, look-alike tags stripped, output schema-validated.
- Budget: `Llm:MonthlyBudgetUsd` (default 2) checked before every call; `Llm:MaxJobsPerRun` (default 30). Worker classifies effectively-Passed jobs after ingest when `Llm:ApiKey` is set.
- Commands (run from repo root): `dotnet run --project src/JobRadar.Worker -- classify [--limit N] [--dry-run]` and `-- eval` (writes `docs/eval/eval-YYYY-MM-DD.md`; states n first and warns when n < 50).
- Human labels are never shown next to LLM output on the labeling screen (keeps eval blind). Rule filter eval uses raw `FilterStatus`, not the override.

### Prompt v2 (Phase 4, round 2)
- `prompts/classifier.v2.md` is the default (`Llm:PromptFile`); v1 stays. Schema, category list and validation are chosen per prompt version.
- v2 adds `isSoftwareRole` and `confidence` (low|medium|high; code clamps `high` to `medium` when there was no description). Missing description and no seniority marker in the title: prompt leans `isNewGradFriendly` to true and states the uncertainty.
- Human label is fully labeled only with isNewGradFriendly + category + `HumanIsSoftwareRole` (labeling screen: Y/N, optional S = non-software, 1-9 = category). Migration `Phase4PromptV2` clears old `Other` labels (job returns to the queue) and sets HumanIsSoftwareRole=true on other existing labels.
- `eval` also reports metrics split by description presence, isSoftwareRole vs human, and a v1-vs-v2 section (`eval --baseline v1`, default = highest older version with rows). Never re-runs the baseline.
