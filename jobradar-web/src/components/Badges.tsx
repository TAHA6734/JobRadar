import type { JobItem } from '../api'
import { FILTER_TEXT, LLM_TEXT, OVERRIDE_TEXT, STATUS_TEXT, sourceBadge } from '../labels'

/** Radar mark. Meaning is never carried by it alone: callers also render text tags; title/aria-label spell it out. */
export function Blip({ job, fresh = false }: { job: JobItem; fresh?: boolean }) {
  const src = sourceBadge(job)
  const both = src.length === 2
  const eff = job.effectiveFilterStatus
  const color = both ? 'text-both' : eff === 'Passed' ? 'text-signal' : eff === 'Rejected' ? 'text-fade' : 'text-dim'
  const label = `${src.length === 2 ? 'İkisi' : src[0]}, ${FILTER_TEXT[eff]}${job.isInternship ? ', Staj' : ''}`
  return (
    <span role="img" aria-label={label} title={label} className={`relative inline-flex h-5 w-5 shrink-0 items-center justify-center rounded-full ${color} ${fresh ? 'blip-new' : ''}`}>
      <svg viewBox="0 0 20 20" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="1.5">
        <circle cx="10" cy="10" r="8.25" strokeWidth="1.75" opacity={both ? 1 : 0.55} />
        {both && <circle cx="10" cy="10" r="5" strokeWidth="1.75" />}
        <circle cx="10" cy="10" r="2.6" strokeWidth="1.75" fill={eff === 'Passed' ? 'currentColor' : 'none'} />
        {job.isInternship && <path d="M10 1.75a8.25 8.25 0 0 1 8.25 8.25" stroke="var(--staj)" strokeWidth="4" />}
      </svg>
    </span>
  )
}

const tag = 'inline-block rounded-sm border px-1.5 py-px text-[13px] leading-5'
type Tone = 'dim' | 'signal' | 'fade' | 'staj' | 'both'
const tones: Record<Tone, string> = {
  dim: 'border-line text-dim', signal: 'border-signal text-signal', fade: 'border-fade text-fade',
  staj: 'border-staj text-staj', both: 'border-both text-both',
}
export const Tag = ({ tone, children }: { tone: Tone; children: React.ReactNode }) => <span className={`${tag} ${tones[tone]}`}>{children}</span>

/** Short text tags: source, filter result, internship, override, status, label. */
export function JobBadges({ job }: { job: JobItem }) {
  const src = sourceBadge(job)
  const eff = job.effectiveFilterStatus
  return (
    <span className="flex flex-wrap gap-1">
      {src.length === 2 ? <Tag tone="both">İkisi</Tag> : <Tag tone="dim">{src[0]}</Tag>}
      <Tag tone={eff === 'Passed' ? 'signal' : eff === 'Rejected' ? 'fade' : 'dim'}>{FILTER_TEXT[eff]}</Tag>
      {job.isInternship && <Tag tone="staj">Staj</Tag>}
      {job.filterOverride && job.filterOverride !== 'Pending' && <Tag tone="staj">{OVERRIDE_TEXT[job.filterOverride]}</Tag>}
      {job.status !== 'Yeni' && <Tag tone="dim">{STATUS_TEXT[job.status]}</Tag>}
      {job.isLabeled && <Tag tone="signal">Etiketli</Tag>}
      {job.fitScore !== null && <Tag tone={job.fitScore >= 70 ? 'signal' : job.fitScore >= 40 ? 'staj' : 'dim'}><span className="num" title="LLM uygunluk puanı">{job.fitScore}</span> puan</Tag>}
      {job.fitScore !== null && job.inputHadDescription === false && <Tag tone="dim">{LLM_TEXT.noDescriptionShort}</Tag>}
    </span>
  )
}

/** Legend for the filter bar. */
export function BlipLegend() {
  const item = (mark: React.ReactNode, text: string) => <span className="flex items-center gap-1.5">{mark}{text}</span>
  const ring = (cls: string, fill: boolean, double = false) => (
    <svg viewBox="0 0 20 20" className={`h-4 w-4 ${cls}`} fill="none" stroke="currentColor" strokeWidth="1.5" aria-hidden>
      <circle cx="10" cy="10" r="8" />{double && <circle cx="10" cy="10" r="5" />}<circle cx="10" cy="10" r="2.2" fill={fill ? 'currentColor' : 'none'} />
    </svg>
  )
  return (
    <span className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-dim" aria-label="İşaret açıklaması">
      {item(ring('text-signal', true), 'Uygun')}
      {item(ring('text-fade', false), 'Filtrelendi')}
      {item(ring('text-both', true, true), 'İkisi: iki kaynak yakaladı')}
      {item(<svg viewBox="0 0 20 20" className="h-4 w-4" fill="none" aria-hidden><circle cx="10" cy="10" r="8" stroke="var(--dim)" strokeWidth="1.5" opacity=".5" /><path d="M10 2a8 8 0 0 1 8 8" stroke="var(--staj)" strokeWidth="2.5" /></svg>, 'Staj')}
    </span>
  )
}
