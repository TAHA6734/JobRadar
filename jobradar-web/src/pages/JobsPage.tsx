import { useEffect, useState } from 'react'
import { api, type JobItem, type Paged } from '../api'
import { JobBadges } from '../components/Badges'
import JobDetailPanel from '../components/JobDetailPanel'
import StatusCard from '../components/StatusCard'

const sel = 'rounded border border-slate-300 bg-white px-2 py-1 text-sm dark:border-slate-600 dark:bg-slate-800'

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

  return (
    <div className="space-y-4">
      <StatusCard />
      <div className="flex flex-wrap items-center gap-2">
        <input value={q} onChange={e => setQ(e.target.value)} placeholder="Başlık / şirket ara…" className={`${sel} w-56`} />
        <select className={sel} value={f.filterStatus} onChange={set('filterStatus')}>
          <option value="">Filtre: hepsi</option><option value="Passed">Uygun</option><option value="Rejected">Filtrelendi</option><option value="Pending">Bekliyor</option>
        </select>
        <select className={sel} value={f.status} onChange={set('status')}>
          <option value="">Durum: hepsi</option><option value="Yeni">Yeni</option><option value="Ilgileniyorum">İlgileniyorum</option><option value="Basvurdum">Başvurdum</option><option value="Elendi">Elendi</option>
        </select>
        <select className={sel} value={f.isInternship} onChange={set('isInternship')}>
          <option value="">Staj: hepsi</option><option value="true">Sadece staj</option><option value="false">Staj hariç</option>
        </select>
        <select className={sel} value={f.source} onChange={set('source')}>
          <option value="">Kaynak: hepsi</option><option value="JSearch">JSearch</option><option value="LinkedInEmail">LinkedIn</option>
        </select>
        <select className={sel} value={f.labeled} onChange={set('labeled')}>
          <option value="">Etiket: hepsi</option><option value="true">Etiketli</option><option value="false">Etiketsiz</option>
        </select>
        <select className={sel} value={f.sort} onChange={set('sort')}>
          <option value="firstSeenAt">Sıra: ilk görülme</option><option value="postedAt">Sıra: ilan tarihi</option><option value="title">Sıra: başlık</option><option value="company">Sıra: şirket</option>
        </select>
      </div>
      {err && <p className="text-red-500">{err}</p>}
      <ul className="space-y-2">
        {data?.items.map(j => (
          <li key={j.id} onClick={() => setOpen(j.id)}
            className="cursor-pointer rounded-lg border border-slate-200 bg-white p-3 hover:border-blue-400 dark:border-slate-700 dark:bg-slate-800">
            <div className="flex flex-wrap items-baseline justify-between gap-2">
              <span className="font-medium">{j.title}</span>
              <span className="text-xs text-slate-500">{new Date(j.firstSeenAt + 'Z').toLocaleDateString('tr-TR')}</span>
            </div>
            <div className="text-sm text-slate-600 dark:text-slate-300">{j.company} · {j.location}</div>
            <div className="mt-1"><JobBadges job={j} /></div>
            {j.effectiveFilterStatus === 'Rejected' && j.filterReason && <div className="mt-1 text-sm text-red-600 dark:text-red-400">Gerekçe: {j.filterReason}</div>}
          </li>
        ))}
        {data?.items.length === 0 && <li className="text-slate-500">Bu filtreyle ilan yok.</li>}
      </ul>
      <div className="flex items-center gap-3 text-sm">
        <button disabled={page <= 1} onClick={() => setPage(page - 1)} className={`${sel} disabled:opacity-40`}>← Önceki</button>
        <span>Sayfa {page} / {pages} · {data?.total ?? 0} ilan</span>
        <button disabled={page >= pages} onClick={() => setPage(page + 1)} className={`${sel} disabled:opacity-40`}>Sonraki →</button>
      </div>
      {open !== null && (
        <JobDetailPanel id={open} onClose={() => setOpen(null)}
          onChanged={u => setData(d => d && { ...d, items: d.items.map(x => (x.id === u.id ? u : x)) })} />
      )}
    </div>
  )
}
