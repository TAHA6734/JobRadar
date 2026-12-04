export type FilterStatus = 'Pending' | 'Passed' | 'Rejected'
export type JobStatus = 'Yeni' | 'Ilgileniyorum' | 'Basvurdum' | 'Elendi'

export interface JobItem {
  id: number; title: string; company: string | null; location: string; source: string; seenInSources: string
  externalUrl: string; status: JobStatus; filterStatus: FilterStatus; filterReason: string | null
  filterOverride: FilterStatus | null; effectiveFilterStatus: FilterStatus; isInternship: boolean
  firstSeenAt: string; postedAt: string | null
  humanIsNewGradFriendly: boolean | null; humanCategory: string | null; humanIsSoftwareRole: boolean | null; isLabeled: boolean
  fitScore: number | null; llmCategory: string | null
}
export interface Classification {
  isNewGradFriendly: boolean; category: string; fitScore: number; summary: string; reasoning: string; techStack: string[]
  model: string; promptVersion: string; inputHadDescription: boolean; createdAt: string
  isSoftwareRole: boolean | null; confidence: string | null
}
export interface JobDetail { item: JobItem; description: string | null; filterOverrideNote: string | null; labeledAt: string | null; classification: Classification | null }
export interface Paged<T> { items: T[]; total: number; page: number; pageSize: number }
export interface RunInfo { source: string; ranAt: string; requestCount: number; fetched: number; inserted: number; error: string | null }
export interface Stats {
  total: number; labeled: number; bySource: Record<string, number>; byFilterStatus: Record<string, number>
  byStatus: Record<string, number>; lastRuns: RunInfo[]; jSearchUsedThisMonth: number; jSearchLimit: number
  gmailReauthRequired: boolean; llmSpentThisMonthUsd: number; llmBudgetUsd: number
}

export type AgentStatus = 'Pending' | 'Running' | 'Completed' | 'Failed'
export interface AgentStep { index: number; toolName: string; argsJson: string; resultSummary: string; isError: boolean }
export interface AgentReport {
  fitSummary: string; strengths: { claim: string; cvEvidence: string }[]; gaps: { skill: string; learningTip: string }[]
  companyBrief: { text: string; sources: string[] }; coverLetterDraft: string; interviewQuestions: string[]
  unverifiedClaims: { term: string; where: string; inJobPosting: boolean; asserted?: boolean }[] | null
}
export interface AgentRun {
  id: number; jobId: number; status: AgentStatus; model: string; stepCount: number; inputTokens: number; outputTokens: number
  webSearchCount: number; estimatedCostUsd: number; error: string | null; report: AgentReport | null; steps: AgentStep[]
}

async function call<T>(url: string, init?: RequestInit): Promise<T> {
  const res = await fetch(url, { ...init, headers: { 'Content-Type': 'application/json' } })
  if (!res.ok) {
    const body = await res.json().catch(() => null)
    throw new Error(body?.error ?? `İstek başarısız (${res.status}). API çalışıyor mu?`)
  }
  return res.json()
}
const patch = <T,>(url: string, body: unknown) => call<T>(url, { method: 'PATCH', body: JSON.stringify(body) })

export const api = {
  jobs: (params: Record<string, string | number | boolean | undefined>) => {
    const qs = new URLSearchParams()
    for (const [k, v] of Object.entries(params)) if (v !== undefined && v !== '') qs.set(k, String(v))
    return call<Paged<JobItem>>(`/api/jobs?${qs}`)
  },
  job: (id: number) => call<JobDetail>(`/api/jobs/${id}`),
  setStatus: (id: number, status: JobStatus) => patch<JobItem>(`/api/jobs/${id}/status`, { status }),
  setOverride: (id: number, override: FilterStatus | null, note?: string) =>
    patch<JobItem>(`/api/jobs/${id}/filter-override`, { override, note }),
  setLabel: (id: number, isNewGradFriendly: boolean | null, category: string | null, isSoftwareRole: boolean | null) =>
    patch<JobItem>(`/api/jobs/${id}/label`, { isNewGradFriendly, category, isSoftwareRole }),
  stats: () => call<Stats>('/api/stats'),
  startAgentRun: (jobId: number) => call<AgentRun>(`/api/jobs/${jobId}/agent-runs`, { method: 'POST' }),
  latestAgentRun: (jobId: number) => call<AgentRun | null>(`/api/jobs/${jobId}/agent-runs/latest`),
  agentRun: (id: number) => call<AgentRun>(`/api/agent-runs/${id}`),
}
