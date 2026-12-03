import { useEffect, useState } from 'react'
import { api, type JobItem, type Paged } from '../api'
import { Blip, BlipLegend, JobBadges } from '../components/Badges'
import JobDetailPanel from '../components/JobDetailPanel'

const sel = 'rounded-sm border border-line bg-panel px-2 py-1 text-sm text-fg'
const DAY = 24 * 3600 * 1000

export default function JobsPage() {
  const [f, setF] = useState({ filterStatus: '', status: '', isInternship: '', source: '', labeled: '', sort: 'firstSeenAt' })
  const [q, setQ] = useState('')
  const [dq, setDq] = useState('')
  const [page, setPage] = useState(1)
  const [data, setData] = useState<Paged<JobItem> | null>(null)
  const [err, setErr] = useState('')
  const [open, setOpen] = useState<number | null>(null)

  useEffect(() => { const t = setTimeout(() => { setDq(q); setPage(1) }, 300); return () => clearTimeout(t) }, [q])
  useEffect(() => {
    api.jobs({ ...f, q: dq, page, pageSize: 25 }).then(d => { setData(d); setErr('') }).catch(e => setErr(e.message))
  }, [f, dq, page])

  const set = (k: keyof typeof f) => (e: React.ChangeEvent<HTMLSelectElement>) => { setF({ ...f, [k]: e.target.value }); setPage(1) }
  const pages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1
  const now = Date.now()

  return (
    <div className="space-y-3">
      <div className="space-y-2">
        <div className="flex flex-wrap items-center gap-2">
          <input value={q} onChange={e => setQ(e.target.value)} placeholder="Başlık veya şirket ara" aria-label="Ara" className={`${sel} w-56 placeholder:text-dim`} />
          <select className={sel} aria-label="Filtre sonucu" value={f.filterStatus} onChange={set('filterStatus')}>
            <option value="">Filtre: hepsi</option><option value="Passed">Uygun</option><option value="Rejected">Filtrelendi</option><option value="Pending">Bekliyor</option>
          </select>
          <select className={sel} aria-label="Başvuru durumu" value={f.status} onChange={set('status')}>
            <option value="">Durum: hepsi</option><option value="Yeni">Yeni</option><option value="Ilgileniyorum">İlgileniyorum</option><option value="Basvurdum">Başvurdum</option><option value="Elendi">Elendi</option>
          </select>
          <select className={sel} aria-label="Staj" value={f.isInternship} onChange={set('isInternship')}>
            <option value="">Staj: hepsi</option><option value="true">Sadece staj</option><option value="false">Staj hariç</option>
          </select>
          <select className={sel} aria-label="Kaynak" value={f.source} onChange={set('source')}>
            <option value="">Kaynak: hepsi</option><option value="JSearch">JSearch</option><option value="LinkedInEmail">LinkedIn</option>
          </select>
          <select className={sel} aria-label="Etiket" value={f.labeled} onChange={set('labeled')}>
            <option value="">Etiket: hepsi</option><option value="true">Etiketli</option><option value="false">Etiketsiz</option>
          </select>
          <select className={sel} aria-label="Sıralama" value={f.sort} onChange={set('sort')}>
            <option value="firstSeenAt">Sıra: ilk görülme</option><option value="postedAt">Sıra: ilan tarihi</option><option value="fitScore">Sıra: puana göre</option><option value="title">Sıra: başlık</option><option value="company">Sıra: şirket</option>
          </select>
        </div>
        <BlipLegend />
      </div>
      {err && <p role="alert" className="text-fade">{err}</p>}

      <div className="grid gap-4 xl:grid-cols-[minmax(0,1.25fr)_minmax(0,1fr)]">
        <div>
          <ul className="divide-y divide-line border-y border-line">
            {data?.items.map(j => {
              const rejected = j.effectiveFilterStatus === 'Rejected'
              return (
                <li key={j.id}>
                  <button onClick={() => setOpen(j.id)} aria-current={open === j.id}
                    className={`t flex w-full gap-3 border-l-2 px-3 py-2 text-left hover:bg-panel ${open === j.id ? 'border-signal bg-sel' : 'border-transparent'}`}>
                    <Blip job={j} fresh={now - new Date(j.firstSeenAt + 'Z').getTime() < DAY} />
                    <span className="min-w-0 flex-1 space-y-1">
                      <span className="flex items-baseline justify-between gap-3">
                        <span className={`truncate text-base font-semibold ${rejected ? 'text-dim' : ''}`}>{j.title}</span>
                        <span className="num shrink-0 text-[13px] text-dim">{new Date(j.firstSeenAt + 'Z').toLocaleDateString('tr-TR', { day: '2-digit', month: '2-digit' })}</span>
                      </span>
                      <span className="flex min-w-0 items-baseline gap-x-3 text-sm">
                        {j.company && <span className="truncate font-medium text-fg">{j.company}</span>}
                        <span className="truncate text-dim">{j.location}</span>
                      </span>
                      <JobBadges job={j} />
                      {rejected && j.filterReason && <span className="block border-l-2 border-fade pl-2 text-sm text-fade">{j.filterReason}</span>}
                    </span>
                  </button>
                </li>
              )
            })}
            {data?.items.length === 0 && <li className="px-3 py-6 text-dim">Bu filtreyle ilan yok. Filtreleri gevşetmeyi deneyin.</li>}
          </ul>
          <div className="mt-3 flex items-center gap-3 text-sm">
            <button disabled={page <= 1} onClick={() => setPage(page - 1)} className={`${sel} disabled:opacity-40`}>Önceki</button>
            <span className="num">{page}/{pages}</span>
            <span className="text-dim"><span className="num">{data?.total ?? 0}</span> ilan</span>
            <button disabled={page >= pages} onClick={() => setPage(page + 1)} className={`${sel} disabled:opacity-40`}>Sonraki</button>
          </div>
        </div>

        <div className="xl:sticky xl:top-4 xl:self-start">
          {open !== null
            ? <JobDetailPanel id={open} onClose={() => setOpen(null)}
                onChanged={u => setData(d => d && { ...d, items: d.items.map(x => (x.id === u.id ? u : x)) })} />
            : <p className="hidden rounded-sm border border-dashed border-line p-6 text-dim xl:block">Ayrıntıları görmek için listeden bir ilan seçin.</p>}
        </div>
      </div>
    </div>
  )
}
