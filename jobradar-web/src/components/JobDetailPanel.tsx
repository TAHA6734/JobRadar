import { useEffect, useState } from 'react'
import { api, type FilterStatus, type JobDetail, type JobItem, type JobStatus } from '../api'
import { STATUSES, STATUS_TEXT, OVERRIDE_TEXT, FILTER_TEXT, LLM_TEXT, NON_SOFTWARE_TEXT, CONFIDENCE_TEXT } from '../labels'
import { Blip, JobBadges, Tag } from './Badges'
import AgentPanel from './AgentPanel'

const btn = 't rounded-sm border px-3 py-1 text-sm'
const idle = 'border-line text-fg hover:border-dim'

export default function JobDetailPanel({ id, onClose, onChanged }: { id: number; onClose: () => void; onChanged: (j: JobItem) => void }) {
  const [d, setD] = useState<JobDetail | null>(null)
  const [note, setNote] = useState('')
  const [err, setErr] = useState('')

  useEffect(() => {
    setD(null); setErr('')
    api.job(id).then(x => { setD(x); setNote(x.filterOverrideNote ?? '') }).catch(e => setErr(e.message))
  }, [id])

  const run = async (p: Promise<JobItem>) => {
    try {
      const item = await p
      setD(prev => (prev ? { ...prev, item } : prev)); onChanged(item); setErr('')
    } catch (e) { setErr((e as Error).message) }
  }

  const j = d?.item
  // Below xl this is a full-screen overlay; from xl up it is the sticky right pane of the master-detail layout.
  return (
    <aside className="card-enter fixed inset-0 z-20 overflow-y-auto bg-panel p-5 xl:static xl:z-auto xl:max-h-[calc(100vh-7rem)] xl:rounded-sm xl:border xl:border-line">
      <button onClick={onClose} className="t float-right rounded-sm border border-line px-2 py-1 text-xs text-dim hover:text-fg">Kapat</button>
      {err && <p role="alert" className="mb-2 text-sm text-fade">{err}</p>}
      {!d && !err && <p className="text-dim">Yükleniyor…</p>}
      {j && d && (
        <div className="space-y-5">
          <div className="space-y-2">
            <div className="flex items-start gap-3">
              <Blip job={j} />
              <div>
                <h2 className="text-xl font-semibold leading-snug">{j.title}</h2>
                <p className="flex flex-wrap gap-x-3 text-sm">{j.company && <span className="font-medium text-fg">{j.company}</span>}<span className="text-dim">{j.location}</span></p>
              </div>
            </div>
            <JobBadges job={j} />
            {j.effectiveFilterStatus === 'Rejected' && j.filterReason && (
              <p className="border-l-2 border-fade pl-2 text-sm text-fade">Gerekçe: {j.filterReason}</p>
            )}
            <p className="num text-dim">#{j.id} ilk görülme {new Date(j.firstSeenAt + 'Z').toLocaleDateString('tr-TR')}</p>
            <a href={j.externalUrl} target="_blank" rel="noreferrer" className="t inline-block rounded-sm bg-both px-3 py-1 text-sm font-medium text-ink hover:opacity-90">LinkedIn'de aç</a>
          </div>

          <section>
            <h3 className="mb-1.5 text-sm font-semibold">Yapay zekâ değerlendirmesi</h3>
            {d.classification ? (
              <div className="space-y-2 text-sm">
                <p><span className="num text-xl font-semibold text-signal">{d.classification.fitScore}</span> <span className="text-dim">/ 100 {LLM_TEXT.fit}</span>{!d.classification.inputHadDescription && <span className="text-staj"> · {LLM_TEXT.noDescriptionShort}</span>}</p>
                <p className="flex flex-wrap gap-1.5"><Tag tone={d.classification.isNewGradFriendly ? 'signal' : 'fade'}>{d.classification.isNewGradFriendly ? LLM_TEXT.newGradYes : LLM_TEXT.newGradNo}</Tag><Tag tone="dim">{d.classification.category}</Tag>{d.classification.isSoftwareRole === false && <Tag tone="staj">{NON_SOFTWARE_TEXT}</Tag>}{d.classification.confidence && <Tag tone="dim">{CONFIDENCE_TEXT[d.classification.confidence] ?? d.classification.confidence}</Tag>}</p>
                <p className="max-w-[72ch]">{d.classification.summary}</p>
                <p className="max-w-[72ch] text-dim">{LLM_TEXT.reasoning}: {d.classification.reasoning}</p>
                {d.classification.techStack.length > 0 && <p className="flex flex-wrap gap-1.5">{d.classification.techStack.map(t => <Tag key={t} tone="dim">{t}</Tag>)}</p>}
                {!d.classification.inputHadDescription && <p className="text-staj">{LLM_TEXT.noDescription}</p>}
                <p className="num text-dim">{d.classification.model} {d.classification.promptVersion}</p>
              </div>
            ) : <p className="text-sm text-dim">{LLM_TEXT.none}</p>}
          </section>

          <AgentPanel jobId={j.id} />

          <section>
            <h3 className="mb-1.5 text-sm font-semibold">Başvuru durumu</h3>
            <div className="flex flex-wrap gap-2">
              {STATUSES.map((s: JobStatus) => (
                <button key={s} onClick={() => run(api.setStatus(j.id, s))} aria-pressed={j.status === s}
                  className={`${btn} ${j.status === s ? 'border-signal bg-signal text-ink' : idle}`}>{STATUS_TEXT[s]}</button>
              ))}
            </div>
          </section>

          <section>
            <h3 className="mb-1.5 text-sm font-semibold">Filtre kararı <span className="font-normal text-dim">(kural: {FILTER_TEXT[j.filterStatus]})</span></h3>
            <input value={note} onChange={e => setNote(e.target.value)} placeholder="Not (isteğe bağlı)"
              className="mb-2 w-full rounded-sm border border-line bg-transparent px-2 py-1 text-sm placeholder:text-dim" />
            <div className="flex flex-wrap gap-2">
              {(['Passed', 'Rejected'] as const).map((o: Exclude<FilterStatus, 'Pending'>) => (
                <button key={o} onClick={() => run(api.setOverride(j.id, o, note))} aria-pressed={j.filterOverride === o}
                  className={`${btn} ${j.filterOverride === o ? 'border-staj bg-staj text-ink' : idle}`}>{OVERRIDE_TEXT[o]}</button>
              ))}
              <button onClick={() => run(api.setOverride(j.id, null))} className={`${btn} ${idle}`}>Kurala bırak</button>
            </div>
          </section>

          <section>
            <h3 className="mb-1.5 text-sm font-semibold">Açıklama</h3>
            <p className="max-w-[72ch] whitespace-pre-wrap text-sm leading-relaxed">{d.description || 'Açıklama yok. LinkedIn e-postasından geldi; bağlantıdan bakın.'}</p>
          </section>
        </div>
      )}
    </aside>
  )
}
