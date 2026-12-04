import { useEffect, useState } from 'react'
import { api, type Stats } from '../api'
import { formatUsd } from '../labels'

const LOGIN_CMD = 'dotnet run --project src/JobRadar.Worker -- gmail-login'
const TICKS = 20

/** Compact top strip: quota ticks, last runs, Gmail re-login warning. */
export default function StatusCard() {
  const [s, setS] = useState<Stats | null>(null)
  const [err, setErr] = useState('')
  const [showCmd, setShowCmd] = useState(false)
  useEffect(() => { api.stats().then(setS).catch(e => setErr(e.message)) }, [])
  if (err) return <div role="alert" className="border-b border-line px-4 py-1.5 text-sm text-fade">{err}</div>
  if (!s) return <div className="h-9 border-b border-line" />
  const on = Math.round((s.jSearchUsedThisMonth / s.jSearchLimit) * TICKS)
  const hot = s.jSearchUsedThisMonth / s.jSearchLimit > 0.85
  return (
    <div className="border-b border-line bg-panel text-[13px]">
      <div className="mx-auto flex max-w-[1800px] flex-wrap items-center gap-x-6 gap-y-1 px-4 py-1.5">
        <span className="flex items-center gap-2" title="JSearch bu ay kullanılan istek">
          <span>JSearch kotası</span>
          <span className="flex gap-px" aria-hidden>
            {Array.from({ length: TICKS }, (_, i) => <span key={i} className={`h-3 w-1 ${i < on ? (hot ? 'bg-fade' : 'bg-signal') : 'bg-line'}`} />)}
          </span>
          <span className="num">{s.jSearchUsedThisMonth}/{s.jSearchLimit}</span>
        </span>
        {s.lastRuns.map(r => (
          <span key={r.source} className="flex items-center gap-1.5" title={r.error ?? undefined}>
            <span className={`h-1.5 w-1.5 rounded-full ${r.error ? 'bg-fade' : 'bg-signal'}`} aria-hidden />
            <span>{r.source}</span>
            <span className="num text-dim">{new Date(r.ranAt + 'Z').toLocaleString('tr-TR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })}</span>
            <span className="num text-dim">+{r.inserted}</span>
            {r.error && <span className="text-fade">{r.error}</span>}
          </span>
        ))}
        {s.lastRuns.length === 0 && <span className="text-dim">Henüz çalışma yok</span>}
        <span className="flex items-center gap-2" title="Bu ay sınıflandırıcı harcaması / aylık bütçe">
          <span>Sınıflandırma</span>
          <span className={`num ${s.llmSpentThisMonthUsd >= s.llmBudgetUsd ? 'text-fade' : ''}`}>{formatUsd(s.llmSpentThisMonthUsd)} / {formatUsd(s.llmBudgetUsd)}</span>
        </span>
        <span className="flex items-center gap-2" title="Bu ay Başvuru Asistanı harcaması / aylık bütçe">
          <span>Asistan</span>
          <span className={`num ${s.agentSpentThisMonthUsd >= s.agentBudgetUsd ? 'text-fade' : ''}`}>{formatUsd(s.agentSpentThisMonthUsd)} / {formatUsd(s.agentBudgetUsd)}</span>
        </span>
        <span className="ml-auto flex gap-4 text-dim">
          <span><span className="num text-signal">{s.byFilterStatus.Passed ?? 0}</span> uygun</span>
          <span><span className="num text-fade">{s.byFilterStatus.Rejected ?? 0}</span> filtrelendi</span>
          <span><span className="num text-fg">{s.labeled}</span> etiketli</span>
          <span><span className="num text-fg">{s.total}</span> ilan</span>
        </span>
        {s.gmailReauthRequired && (
          <button onClick={() => setShowCmd(v => !v)} aria-expanded={showCmd}
            className="rounded-sm border border-staj px-2 py-0.5 font-medium text-staj">Gmail girişi gerekli: komutu göster</button>
        )}
      </div>
      {s.gmailReauthRequired && showCmd && (
        <div className="mx-auto flex max-w-[1800px] flex-wrap items-center gap-3 px-4 pb-2">
          <span className="text-dim">Token süresi dolmuş. Terminalde çalıştırın:</span>
          <code className="num rounded-sm bg-ink px-2 py-1">{LOGIN_CMD}</code>
          <button className="underline" onClick={() => navigator.clipboard.writeText(LOGIN_CMD)}>Komutu kopyala</button>
        </div>
      )}
    </div>
  )
}
