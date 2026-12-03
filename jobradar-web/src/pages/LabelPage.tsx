import { useCallback, useEffect, useState } from 'react'
import { api, type JobDetail, type JobItem } from '../api'
import { Blip, JobBadges } from '../components/Badges'
import { CATEGORIES, CATEGORY_HEADING, LABEL_TARGET, NON_SOFTWARE_TEXT, SOFTWARE_TEXT } from '../labels'

/**
 * Queue: not-fully-labeled jobs, effectively Passed first, then Rejected, each by id (server sort=labelQueue).
 * Flow: Y/N (+ optional S = non-software) -> category 1-9 -> saved, auto-advance. → skips, ← goes back.
 */
export default function LabelPage() {
  const [queue, setQueue] = useState<JobItem[]>([])
  const [idx, setIdx] = useState(0)
  const [detail, setDetail] = useState<JobDetail | null>(null)
  const [fit, setFit] = useState<boolean | null>(null)
  const [nonSoftware, setNonSoftware] = useState(false)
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
    setDetail(null); setFit(job?.humanIsNewGradFriendly ?? null); setNonSoftware(job?.humanIsSoftwareRole === false)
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
      await api.setLabel(job.id, fit, category, !nonSoftware)
      if (!was) setLabeled(n => n + 1)
      setMsg(''); next()
    } catch (e) { setMsg((e as Error).message) }
  }, [job, fit, nonSoftware, next])

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      const t = e.target as HTMLElement
      if (t.tagName === 'INPUT' || t.tagName === 'TEXTAREA' || e.ctrlKey || e.metaKey || e.altKey) return
      const k = e.key.toLowerCase()
      if (k === 'y') setFit(true)
      else if (k === 'n') setFit(false)
      else if (k === 's') setNonSoftware(v => !v)
      else if (k >= '1' && k <= '9') save(CATEGORIES[Number(k) - 1])
      else if (e.key === 'ArrowRight') next()
      else if (e.key === 'ArrowLeft') setIdx(i => Math.max(0, i - 1))
      else return
      e.preventDefault()
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [save, next])

  const SEG = LABEL_TARGET
  const key = 'num inline-block min-w-[1.6em] rounded-sm border border-dim px-1 text-center text-fg'
  return (
    <div className="mx-auto max-w-4xl space-y-5">
      <div>
        <div className="mb-1.5 flex items-baseline justify-between">
          <span className="text-lg"><span className="num text-2xl font-medium text-signal">{labeled}</span> <span className="num text-dim">/ {LABEL_TARGET}</span> tam etiketli</span>
          <span className="text-sm text-dim">Kuyruk <span className="num">{queue.length ? idx + 1 : 0}/{queue.length}</span></span>
        </div>
        <div className="flex gap-px" role="progressbar" aria-valuemin={0} aria-valuemax={LABEL_TARGET} aria-valuenow={Math.min(labeled, LABEL_TARGET)} aria-label="Etiketleme ilerlemesi">
          {Array.from({ length: SEG }, (_, i) => <span key={i} className={`h-2.5 flex-1 ${i < labeled ? 'bg-signal' : 'bg-line'}`} />)}
        </div>
      </div>
      {msg && <p role="alert" className="border-l-2 border-staj pl-2 text-staj">{msg}</p>}
      {loaded && !job && <p className="border border-signal p-4 text-signal">Etiketsiz ilan kalmadı.</p>}
      {job && (
        <article key={job.id} className="card-enter space-y-4 rounded-sm border border-line bg-panel p-6">
          <div className="flex items-start gap-3">
            <Blip job={job} />
            <div className="min-w-0">
              <h2 className="text-4xl font-semibold leading-tight tracking-tight">{job.title}</h2>
              <p className="mt-1 flex flex-wrap gap-x-4 text-xl">{job.company && <span className="font-medium">{job.company}</span>}<span className="text-dim">{job.location}</span></p>
            </div>
          </div>
          <JobBadges job={job} />
          {job.effectiveFilterStatus === 'Rejected' && job.filterReason && <p className="border-l-2 border-fade pl-2 text-fade">Kural gerekçesi: {job.filterReason}</p>}
          <a href={job.externalUrl} target="_blank" rel="noreferrer" className="inline-block text-sm text-both underline">LinkedIn'de aç</a>
          <p className="max-h-80 max-w-[70ch] overflow-y-auto whitespace-pre-wrap text-base leading-relaxed">
            {detail ? detail.description || 'Açıklama yok. Bağlantıdan bakın.' : 'Yükleniyor…'}
          </p>
          <div className="grid grid-cols-2 gap-3">
            <div aria-pressed={fit === true} className={`rounded-sm border-2 px-4 py-3 text-xl ${fit === true ? 'border-signal bg-signal font-semibold text-ink' : 'border-line'}`}><span className={`${key} mr-2 ${fit === true ? '!border-ink !text-ink' : ''}`}>Y</span>Yeni mezuna uygun</div>
            <div aria-pressed={fit === false} className={`rounded-sm border-2 px-4 py-3 text-xl ${fit === false ? 'border-fade bg-fade font-semibold text-ink' : 'border-line'}`}><span className={`${key} mr-2 ${fit === false ? '!border-ink !text-ink' : ''}`}>N</span>Değil</div>
          </div>
          <div role="group" aria-label="Yazılım işi mi?" className="grid grid-cols-2 overflow-hidden rounded-sm border-2 border-line">
            <button type="button" aria-pressed={!nonSoftware} onClick={() => setNonSoftware(false)}
              className={`px-4 py-4 text-2xl ${!nonSoftware ? 'bg-signal font-bold text-ink' : 'text-dim'}`}>{SOFTWARE_TEXT}</button>
            <button type="button" aria-pressed={nonSoftware} onClick={() => setNonSoftware(true)}
              className={`border-l-2 border-line px-4 py-4 text-2xl ${nonSoftware ? 'bg-staj font-bold text-ink' : 'text-dim'}`}>
              {NON_SOFTWARE_TEXT} <span className={`${key} ml-2 text-base ${nonSoftware ? '!border-ink !text-ink' : ''}`}>S</span>
            </button>
          </div>
          <h3 className="text-lg font-semibold">{nonSoftware ? CATEGORY_HEADING.nonSoftware : CATEGORY_HEADING.software}</h3>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
            {CATEGORIES.map((c, i) => (
              <button key={c} onClick={() => save(c)} aria-pressed={job.humanCategory === c}
                className={`t flex items-center gap-2 rounded-sm border px-3 py-2.5 text-left text-base ${job.humanCategory === c ? 'border-both text-both' : 'border-line hover:border-dim'}`}>
                <span className={key}>{i + 1}</span>{c}
              </button>
            ))}
          </div>
        </article>
      )}
      <p className="flex flex-wrap items-center gap-x-5 gap-y-1 text-[15px] text-dim">
        <span><span className={key}>Y</span> <span className={key}>N</span> uygunluk, <span className={key}>S</span> yazılım dışı</span>
        <span><span className={key}>1</span>-<span className={key}>9</span> kategori, kaydeder ve sonrakine geçer</span>
        <span><span className={key}>←</span> <span className={key}>→</span> geri / atla</span>
      </p>
    </div>
  )
}
