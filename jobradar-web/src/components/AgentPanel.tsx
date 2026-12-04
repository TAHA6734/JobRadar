import { useEffect, useState } from 'react'
import { api, type AgentRun, type AgentStep } from '../api'
import { AGENT_TEXT as T } from '../labels'
import { Tag } from './Badges'

const safeUrl = (u: string) => /^https?:\/\//i.test(u)

function stepLabel(s: AgentStep) {
  let label = T.tool[s.toolName] ?? s.toolName
  if (s.toolName === 'search_company') {
    try { label += `: ${JSON.parse(s.argsJson).query ?? ''}` } catch { /* args are shown as label only */ }
  }
  return label
}

export default function AgentPanel({ jobId }: { jobId: number }) {
  const [run, setRun] = useState<AgentRun | null>(null)
  const [err, setErr] = useState('')
  const [copied, setCopied] = useState(false)
  const active = run?.status === 'Pending' || run?.status === 'Running'

  useEffect(() => {
    setRun(null); setErr('')
    api.latestAgentRun(jobId).then(setRun).catch(e => setErr(e.message))
  }, [jobId])

  // Poll the trace while the Worker processes the run.
  useEffect(() => {
    if (!run || !active) return
    const t = setInterval(() => { api.agentRun(run.id).then(setRun).catch(e => setErr(e.message)) }, 2000)
    return () => clearInterval(t)
  }, [run?.id, active])

  const start = () => { setErr(''); api.startAgentRun(jobId).then(setRun).catch(e => setErr(e.message)) }
  const copy = (text: string) => navigator.clipboard.writeText(text).then(() => { setCopied(true); setTimeout(() => setCopied(false), 1500) })
  const r = run?.report

  return (
    <section>
      <h3 className="mb-1.5 text-sm font-semibold">{T.title}</h3>
      <p className="mb-2 text-xs text-dim">{T.note}</p>
      <button onClick={start} disabled={active} className="t rounded-sm border border-line px-3 py-1 text-sm hover:border-dim disabled:opacity-50">
        {run ? T.restart : T.start}
      </button>
      {err && <p role="alert" className="mt-2 text-sm text-fade">{err}</p>}

      {run && (
        <div className="mt-3 space-y-3 text-sm">
          {active && <p className="text-dim">{run.status === 'Pending' ? T.pending : T.running}</p>}
          {run.steps.length > 0 && (
            <ol className="space-y-0.5">
              {run.steps.map((s, i) => (
                <li key={i} className={s.isError ? 'text-fade' : 'text-dim'}>
                  <span className="num">{s.index}.</span> {stepLabel(s)}{s.isError && ` — ${s.resultSummary}`}
                </li>
              ))}
            </ol>
          )}
          {run.status === 'Failed' && <p role="alert" className="text-fade">{T.failed}: {run.error}</p>}
          <p className="num text-dim">{run.model} · {run.stepCount} adım · {run.webSearchCount} arama · ${run.estimatedCostUsd.toFixed(4)}</p>

          {r && (
            <div className="space-y-4">
              <p className="max-w-[72ch]">{r.fitSummary}</p>

              {r.unverifiedClaims && r.unverifiedClaims.length > 0 && (
                <div role="alert" className={`border-l-2 pl-2 ${r.unverifiedClaims.some(c => c.asserted) ? 'border-fade' : 'border-staj'}`}>
                  <p className={`font-semibold ${r.unverifiedClaims.some(c => c.asserted) ? 'text-fade' : 'text-staj'}`}>{T.unverified}</p>
                  <p className="text-dim">{T.unverifiedHint}</p>
                  <ul className="mt-1 flex flex-wrap gap-1.5">
                    {r.unverifiedClaims.map((c, i) => (
                      <li key={i}><Tag tone={c.asserted ? 'fade' : c.inJobPosting ? 'dim' : 'staj'}><span className={c.asserted ? 'font-semibold' : ''}>{c.term} · {T.where[c.where] ?? c.where}{c.asserted ? ` · ${T.assertedWarn}` : c.inJobPosting && ` · ${T.inPosting}`}</span></Tag></li>
                    ))}
                  </ul>
                </div>
              )}

              <div>
                <h4 className="font-semibold">{T.strengths}</h4>
                <ul className="list-disc space-y-1 pl-5">{r.strengths.map((s, i) => <li key={i}>{s.claim} <span className="text-dim">— {s.cvEvidence}</span></li>)}</ul>
              </div>
              <div>
                <h4 className="font-semibold">{T.gaps}</h4>
                <ul className="list-disc space-y-1 pl-5">{r.gaps.map((g, i) => <li key={i}>{g.skill} <span className="text-dim">— {g.learningTip}</span></li>)}</ul>
              </div>

              <div>
                <h4 className="font-semibold">{T.company}</h4>
                {r.companyBrief.sources.length === 0
                  ? <p className="text-staj">{T.noSources}</p>
                  : <>
                      <p className="max-w-[72ch]">{r.companyBrief.text}</p>
                      <p className="mt-1 text-dim">{T.sources}:</p>
                      <ul className="list-disc pl-5">
                        {r.companyBrief.sources.filter(safeUrl).map(u => <li key={u}><a href={u} target="_blank" rel="noopener noreferrer" className="break-all underline">{u}</a></li>)}
                      </ul>
                    </>}
              </div>

              {r.coverLetterDraft && (
                <div>
                  <div className="flex items-center gap-2">
                    <h4 className="font-semibold">{T.letter}</h4>
                    <button onClick={() => copy(r.coverLetterDraft)} className="t rounded-sm border border-line px-2 py-0.5 text-xs hover:border-dim">{copied ? T.copied : T.copy}</button>
                  </div>
                  <p className="mt-1 max-w-[72ch] whitespace-pre-wrap">{r.coverLetterDraft}</p>
                </div>
              )}

              <div>
                <h4 className="font-semibold">{T.questions}</h4>
                <ol className="list-decimal space-y-1 pl-5">{r.interviewQuestions.map((q, i) => <li key={i}>{q}</li>)}</ol>
              </div>
            </div>
          )}
        </div>
      )}
    </section>
  )
}
