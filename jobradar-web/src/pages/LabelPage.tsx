import { useCallback, useEffect, useState } from 'react'
import { api, type JobDetail, type JobItem } from '../api'
import { JobBadges } from '../components/Badges'
import { CATEGORIES, LABEL_TARGET } from '../labels'

/**
 * Queue: not-fully-labeled jobs, effectively Passed first, then Rejected, each by id (server sort=labelQueue).
 * Flow: Y/N -> category 1-7 -> saved, auto-advance. → skips, ← goes back.
 */
export default function LabelPage() {
  const [queue, setQueue] = useState<JobItem[]>([])
  const [idx, setIdx] = useState(0)
  const [detail, setDetail] = useState<JobDetail | null>(null)
  const [fit, setFit] = useState<boolean | null>(null)
  const [labeled, setLabeled] = useState(0)
  const [msg, setMsg] = useState('')
  const [loaded, setLoaded] = useState(false)

  const loadQueue = useCallback(async () => {
    try {
      const [d, s] = await Promise.all([api.jobs({ labeled: false, sort: 'labelQueue', pageSize: 100 }), api.stats()])
      setQueue(d.items); setIdx(0); setLabeled(s.labeled); setLoaded(true); setMsg('')
    } catch (e) { setMsg((e as Error).message) }
  }, [])
  useEffect(() => { loadQueue() }, [loadQueue])

  const job = queue[idx]
  useEffect(() => {
    setDetail(null); setFit(job?.humanIsNewGradFriendly ?? null)
    if (job) api.job(job.id).then(setDetail).catch(e => setMsg(e.message))
  }, [job])

  const next = useCallback(() => {
    if (idx + 1 >= queue.length) loadQueue(); else setIdx(idx + 1)
  }, [idx, queue.length, loadQueue])

  const save = useCallback(async (category: string) => {
    if (!job) return
    if (fit === null) { setMsg('Önce Y (uygun) ya da N (değil) tuşuna basın.'); return }
    try {
      const was = job.isLabeled
      await api.setLabel(job.id, fit, category)
      if (!was) setLabeled(n => n + 1)
      setMsg(''); next()
    } catch (e) { setMsg((e as Error).message) }
  }, [job, fit, next])

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const t = e.target as HTMLElement
      if (t.tagName === 'INPUT' || t.tagName === 'TEXTAREA' || e.ctrlKey || e.metaKey || e.altKey) return
      const k = e.key.toLowerCase()
      if (k === 'y') setFit(true)
      else if (k === 'n') setFit(false)
      else if (k >= '1' && k <= '7') save(CATEGORIES[Number(k) - 1])
      else if (e.key === 'ArrowRight') next()
      else if (e.key === 'ArrowLeft') setIdx(i => Math.max(0, i - 1))
      else return
      e.preventDefault()
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [save, next])

  const pct = Math.min(100, Math.round((labeled / LABEL_TARGET) * 100))
  return (
    <div className="mx-auto max-w-3xl space-y-4">
      <div>
        <div className="flex justify-between text-sm"><span>{labeled} / {LABEL_TARGET} tam etiketli</span><span>Kuyruk: {queue.length ? idx + 1 : 0} / {queue.length}</span></div>
        <div className="mt-1 h-2 rounded bg-slate-200 dark:bg-slate-700"><div className="h-2 rounded bg-green-500" style={{ width: `${pct}%` }} /></div>
      </div>
      {msg && <p className="text-sm text-amber-600 dark:text-amber-400">{msg}</p>}
      {loaded && !job && <p className="rounded border border-green-400 p-4">Etiketsiz ilan kalmadı. 🎉</p>}
      {job && (
        <article className="space-y-3 rounded-lg border border-slate-200 bg-white p-5 dark:border-slate-700 dark:bg-slate-800">
          <h2 className="text-xl font-semibold">{job.title}</h2>
          <p className="text-slate-600 dark:text-slate-300">{job.company} · {job.location}</p>
          <JobBadges job={job} />
          {job.effectiveFilterStatus === 'Rejected' && job.filterReason && <p className="text-sm text-red-600 dark:text-red-400">Kural gerekçesi: {job.filterReason}</p>}
          <a href={job.externalUrl} target="_blank" rel="noreferrer" className="inline-block text-sm text-blue-600 underline dark:text-blue-400">LinkedIn'de aç ↗</a>
          <p className="max-h-72 overflow-y-auto whitespace-pre-wrap text-sm text-slate-700 dark:text-slate-300">
            {detail ? detail.description || 'Açıklama yok — bağlantıdan bakın.' : 'Yükleniyor…'}
          </p>
          <div className="flex gap-2">
            <span className={`rounded px-3 py-1 text-sm ${fit === true ? 'bg-green-600 text-white' : 'bg-slate-200 dark:bg-slate-700'}`}>Y · Yeni mezuna uygun</span>
            <span className={`rounded px-3 py-1 text-sm ${fit === false ? 'bg-red-600 text-white' : 'bg-slate-200 dark:bg-slate-700'}`}>N · Değil</span>
          </div>
          <div className="flex flex-wrap gap-2">
            {CATEGORIES.map((c, i) => (
              <button key={c} onClick={() => save(c)}
                className={`rounded border px-3 py-1 text-sm ${job.humanCategory === c ? 'border-blue-600' : 'border-slate-300 dark:border-slate-600'}`}>
                <kbd className="mr-1 font-mono text-slate-500">{i + 1}</kbd>{c}
              </button>
            ))}
          </div>
          <p className="text-xs text-slate-500">Y/N → kategori (1-7) → kaydedilir ve sonraki ilana geçer · → atla · ← geri</p>
        </article>
      )}
    </div>
  )
}
