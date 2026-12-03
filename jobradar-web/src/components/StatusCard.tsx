import { useEffect, useState } from 'react'
import { api, type Stats } from '../api'

const LOGIN_CMD = 'dotnet run --project src/JobRadar.Worker -- gmail-login'

export default function StatusCard() {
  const [s, setS] = useState<Stats | null>(null)
  const [err, setErr] = useState('')
  useEffect(() => { api.stats().then(setS).catch(e => setErr(e.message)) }, [])
  if (err) return <div className="rounded border border-red-300 p-3 text-sm text-red-600">{err}</div>
  if (!s) return null
  const pct = Math.min(100, Math.round((s.jSearchUsedThisMonth / s.jSearchLimit) * 100))
  return (
    <div className="space-y-3 rounded-lg border border-slate-200 bg-white p-4 text-sm dark:border-slate-700 dark:bg-slate-800">
      <h2 className="font-semibold">Sistem durumu</h2>
      {s.gmailReauthRequired && (
        <div className="rounded border border-amber-400 bg-amber-50 p-3 text-amber-900 dark:bg-amber-900/30 dark:text-amber-200">
          <p className="font-medium">Gmail yeniden giriş gerekiyor (token süresi dolmuş).</p>
          <code className="mt-1 block break-all rounded bg-black/10 p-1 text-xs">{LOGIN_CMD}</code>
          <button className="mt-1 text-xs underline" onClick={() => navigator.clipboard.writeText(LOGIN_CMD)}>Komutu kopyala</button>
        </div>
      )}
      <div>
        <div className="flex justify-between"><span>JSearch kotası (bu ay)</span><span>{s.jSearchUsedThisMonth} / {s.jSearchLimit}</span></div>
        <div className="mt-1 h-2 rounded bg-slate-200 dark:bg-slate-700"><div className={`h-2 rounded ${pct > 85 ? 'bg-red-500' : 'bg-blue-500'}`} style={{ width: `${pct}%` }} /></div>
      </div>
      <ul className="space-y-1">
        {s.lastRuns.map(r => (
          <li key={r.source} className="flex justify-between gap-2">
            <span>{r.source}</span>
            <span className={r.error ? 'text-red-500' : 'text-slate-500 dark:text-slate-400'}>
              {new Date(r.ranAt + 'Z').toLocaleString('tr-TR')} · {r.fetched} çekildi, {r.inserted} yeni{r.error ? ` · ${r.error}` : ''}
            </span>
          </li>
        ))}
        {s.lastRuns.length === 0 && <li className="text-slate-500">Henüz çalışma yok.</li>}
      </ul>
      <div className="text-slate-500 dark:text-slate-400">
        Toplam {s.total} ilan · Uygun {s.byFilterStatus.Passed ?? 0} · Filtrelendi {s.byFilterStatus.Rejected ?? 0} · Bekliyor {s.byFilterStatus.Pending ?? 0} · Etiketli {s.labeled}
      </div>
    </div>
  )
}
