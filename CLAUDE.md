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
  OAuth credentials file lives OUTSIDE the repo: %USERPROFILE%\secrets\jobradar\credentials.json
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
- Commands (run from repo root): `dotnet run --project src/JobRadar.Worker -- classify [--limit N] [--dry-run]` and `-- eval` (writes `docs/eval/eval-YYYY-MM-DD.md` under the repo root, whatever the working directory; states n first and warns when n < 50).
- Human labels are never shown next to LLM output on the labeling screen (keeps eval blind). Rule filter eval uses raw `FilterStatus`, not the override.

### Prompt v2 (Phase 4, round 2)
- `prompts/classifier.v2.md` is the default (`Llm:PromptFile`); v1 stays. Schema, category list and validation are chosen per prompt version.
- v2 adds `isSoftwareRole` and `confidence` (low|medium|high; code clamps `high` to `medium` when there was no description). Missing description and no seniority marker in the title: prompt leans `isNewGradFriendly` to true and states the uncertainty.
- Human label is fully labeled only with isNewGradFriendly + category + `HumanIsSoftwareRole` (labeling screen: Y/N, optional S = non-software, 1-9 = category). Migration `Phase4PromptV2` clears old `Other` labels (job returns to the queue) and sets HumanIsSoftwareRole=true on other existing labels.
- `eval` also reports metrics split by description presence, isSoftwareRole vs human, and a v1-vs-v2 section (`eval --baseline v1`, default = highest older version with rows). Never re-runs the baseline.

## Phase 6 notes (Application Assistant agent)
- Flow: dashboard button → `POST /api/jobs/{id}/agent-runs` creates `AgentRuns(Pending)` (API never sees the LLM key) → Worker `AgentRunWorker` (every `Agent:PollSeconds`=10) claims it atomically and runs `AgentRunner`. CLI: `dotnet run --project src/JobRadar.Worker -- assist --job N [--dry-run]` (dry-run = no LLM call, no row).
- Loop (`Business/Agent`): `IAgentModel` (provider-agnostic, stateful per run; `AnthropicAgentModel` uses the official SDK, manual tool-use loop) with tools `get_job_detail`, `read_cv`, `search_company`, `save_report`. No tool can send anything. Limits: `Agent:MaxSteps`=8 model turns, `MaxRunSeconds`=120, budget `Agent:MonthlyBudgetUsd`=1 (sum of `AgentRuns.EstimatedCostUsd`, separate from `Llm:MonthlyBudgetUsd`) checked before every step; exceeded → Status=Failed with a Turkish `Error`.
- `search_company` is a CLIENT tool: code first rejects queries containing the candidate's name (`Agent:CandidateName` secret, else the first `# ` heading of cv.md), then runs Anthropic's server web search (`web_search_20250305`, verified on Haiku 5.5) in a context-free sub-call that only receives the query. Max 3 per run. Search tokens + $0.01/search count in the run cost.
- `companyBrief` rests on web results only: URLs not returned by a search are dropped; no sources → text is forced to "Kaynak bulunamadı." and the UI says so. `ClaimChecker` flags technology names (list `Agent:TechTerms`) in the letter/strengths that cv.md never mentions (`unverifiedClaims`, `inJobPosting` = softer warning). It is a warning, not proof.
- Job text, CV and web results are untrusted: `<job_posting>`, `<candidate_cv>`, `<web_results>` blocks with look-alike tags stripped; unknown tool names return `is_error`.
- Config: `Agent` section in Worker appsettings; secrets via `dotnet user-secrets set "Agent:CvPath" "C:\path\cv.md" --project src/JobRadar.Worker` (cv.md lives outside the repo, no contact details). The key is the same `Llm:ApiKey`. Prompts: `prompts/agent.v2.md` is the default (`Agent:PromptFile`; natural Turkish report fields, "ilan", no cliché letter closings, technology tied only to the CV project that uses it, injection attempts ignored silently); `agent.v1.md` stays untouched because runs #1-3 are recorded with `PromptVersion=v1`. Tables `AgentRuns` / `AgentSteps` (trace) via migration `Phase6Agent`.
- Tests: `AgentTests.cs` with `FakeAgentModel` / `FakeSearcher` (no real API).
- Output limits: `Agent:MaxOutputTokens`=16000 per model turn (thinking included) and `Agent:Effort`="low" (Haiku 5.5: no `budget_tokens`, effort is the thinking control). A `max_tokens` stop is retried once, same step, with 2x the limit (cap 64000; the cut turn is discarded, both attempts are billed and traced as a `model_turn` error row); a second cut fails the run. Each model turn logs stop_reason and output tokens (the API reports no separate thinking-token count, only thinking block count is logged).
- The report is saved by TWO strict tools (live runs #2/#4/#5: with one big input the model ran a long string on into the next field): `save_report` (schema order `strengths, gaps, interviewQuestions, companyBrief, fitSummary`; no cover letter; does not end the run) then `save_cover_letter` (single field `coverLetterDraft`; ends the run; before a successful `save_report` it returns an error that is not counted as invalid). Runner merges both into ONE `AgentReport` in `AgentRuns.ReportJson` (same JSON as before); `ClaimChecker` runs again on the final letter. Schemas built with `InputSchema.FromRawUnchecked` so top-level `additionalProperties:false` survives; all fields required, no unions. Strict guarantees structure, NOT string contents: `AgentReport.Parse`/`ParseCoverLetter` REJECT (no auto-cut) any string containing another report field's JSON key (`"interviewQuestions":`) or tag, and the error names the field path and says where the content belongs (e.g. "coverLetterDraft yalnızca ön yazı metnini içermeli, [AD SOYAD] ile bitmeli. Mülakat sorularını save_report'un interviewQuestions dizisine koy."). Array/object fields that arrive as JSON strings are parsed once (known fields only). Errors to the model name the field and the expected shape (no .NET exception text). `Agent:MaxInvalidReports`=3 failed saves PER TOOL end the run ("Rapor şeması 3 kez geçersiz" / "Ön yazı şeması ..."); the last invalid draft (<= 20K chars) is kept in `AgentSteps.ArgsJson` (nvarchar(max), migration `Phase6ArgsJsonMax`). `Agent:MaxSteps`=10. If `save_report` succeeded but the run then fails for any reason (3 bad letters, step/time/budget limit), `FailAsync` still writes the analysis to `ReportJson` with `CoverLetterDraft=""`, Status=Failed and `Error="Ön yazı oluşturulamadı; analiz raporu kaydedildi."` (original reason is logged); the dashboard shows the report and hides the letter block when it is empty.
- Web search accounting: `search_company` passes the run's remaining allowance (`Agent:MaxWebSearches`=3, at most `Agent:MaxSearchesPerCall`=2) as the inner call's `max_uses`. Count and cost come from the API's `usage.server_tool_use.web_search_requests` (one call can run 2 searches), feed `AgentRuns.WebSearchCount/EstimatedCostUsd` and so the monthly agent budget. A `max_uses_exceeded` block is an error only when no result arrived at all; earlier results/sources of the same call are kept.
- **Prompt v3 + strong claim warning**: `prompts/agent.v3.md` is the default (v1/v2 stay). `ClaimChecker` sets `Asserted=true` when a technology missing from the CV shares a sentence with a first-person action verb (`Agent:ClaimVerbs`) and no "deneyimim yok / öğrenmek isterim / henüz" softener, and for invented durations ("son bir yıldır", "2 yıllık") not present in the CV; date ranges never match. The dashboard shows Asserted in red ("CV'nde yok ama yapılmış gibi yazılmış"); non-asserted keep the soft "ilanda geçiyor" label.
- README.md (Phase 7 part 2) was written from docs/eval/eval-2026-12-04.md, appsettings and DB aggregates. Keep README numbers in sync when a new eval report is generated.
