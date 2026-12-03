import { useEffect, useState } from 'react'
import { api, type FilterStatus, type JobDetail, type JobItem, type JobStatus } from '../api'
import { STATUSES, STATUS_TEXT, OVERRIDE_TEXT } from '../labels'
import { JobBadges } from './Badges'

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
  return (
    <aside className="fixed inset-y-0 right-0 z-10 w-full max-w-xl overflow-y-auto border-l border-slate-200 bg-white p-5 shadow-xl dark:border-slate-700 dark:bg-slate-800">
      <button onClick={onClose} className="float-right text-slate-500 hover:text-slate-900 dark:hover:text-white">✕ Kapat</button>
      {err && <p className="mb-2 text-sm text-red-500">{err}</p>}
      {j && d && (
        <div className="space-y-4">
          <div>
            <h2 className="text-lg font-semibold">{j.title}</h2>
            <p className="text-slate-600 dark:text-slate-300">{j.company} · {j.location}</p>
            <div className="mt-2"><JobBadges job={j} /></div>
            {j.effectiveFilterStatus === 'Rejected' && j.filterReason && <p className="mt-2 text-sm text-red-600 dark:text-red-400">Gerekçe: {j.filterReason}</p>}
          </div>
          <a href={j.externalUrl} target="_blank" rel="noreferrer" className="inline-block rounded bg-blue-600 px-3 py-1.5 text-sm text-white hover:bg-blue-700">LinkedIn'de aç ↗</a>

          <section>
            <h3 className="mb-1 text-sm font-semibold">Başvuru durumu</h3>
            <div className="flex flex-wrap gap-2">
              {STATUSES.map((s: JobStatus) => (
                <button key={s} onClick={() => run(api.setStatus(j.id, s))}
                  className={`rounded border px-3 py-1 text-sm ${j.status === s ? 'border-blue-600 bg-blue-600 text-white' : 'border-slate-300 dark:border-slate-600'}`}>{STATUS_TEXT[s]}</button>
              ))}
            </div>
          </section>

          <section>
            <h3 className="mb-1 text-sm font-semibold">Filtre kararı (kural: {j.filterStatus === 'Passed' ? 'Uygun' : j.filterStatus === 'Rejected' ? 'Filtrelendi' : 'Bekliyor'})</h3>
            <input value={note} onChange={e => setNote(e.target.value)} placeholder="Not (isteğe bağlı)"
              className="mb-2 w-full rounded border border-slate-300 bg-transparent px-2 py-1 text-sm dark:border-slate-600" />
            <div className="flex flex-wrap gap-2">
              {(['Passed', 'Rejected'] as const).map((o: Exclude<FilterStatus, 'Pending'>) => (
                <button key={o} onClick={() => run(api.setOverride(j.id, o, note))}
                  className={`rounded border px-3 py-1 text-sm ${j.filterOverride === o ? 'border-amber-600 bg-amber-600 text-white' : 'border-slate-300 dark:border-slate-600'}`}>{OVERRIDE_TEXT[o]}</button>
              ))}
              <button onClick={() => run(api.setOverride(j.id, null))} className="rounded border border-slate-300 px-3 py-1 text-sm dark:border-slate-600">Kurala bırak</button>
            </div>
          </section>

          <section>
            <h3 className="mb-1 text-sm font-semibold">Açıklama</h3>
            <p className="whitespace-pre-wrap text-sm text-slate-700 dark:text-slate-300">{d.description || 'Açıklama yok (LinkedIn e-postasından geldi; bağlantıdan bakın).'}</p>
          </section>
        </div>
      )}
    </aside>
  )
}
