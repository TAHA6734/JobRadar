import type { JobItem } from '../api'
import { FILTER_TEXT, OVERRIDE_TEXT, STATUS_TEXT, sourceBadge } from '../labels'

const base = 'inline-block rounded px-1.5 py-0.5 text-xs font-medium'

export function Badge({ children, tone }: { children: React.ReactNode; tone: 'slate' | 'green' | 'red' | 'amber' | 'blue' | 'violet' }) {
  const tones = {
    slate: 'bg-slate-200 text-slate-700 dark:bg-slate-700 dark:text-slate-200',
    green: 'bg-green-100 text-green-800 dark:bg-green-900/50 dark:text-green-300',
    red: 'bg-red-100 text-red-800 dark:bg-red-900/50 dark:text-red-300',
    amber: 'bg-amber-100 text-amber-800 dark:bg-amber-900/50 dark:text-amber-300',
    blue: 'bg-blue-100 text-blue-800 dark:bg-blue-900/50 dark:text-blue-300',
    violet: 'bg-violet-100 text-violet-800 dark:bg-violet-900/50 dark:text-violet-300',
  }
  return <span className={`${base} ${tones[tone]}`}>{children}</span>
}

export function JobBadges({ job }: { job: JobItem }) {
  const eff = job.effectiveFilterStatus
  return (
    <span className="flex flex-wrap gap-1">
      {sourceBadge(job).map(s => <Badge key={s} tone="blue">{s}</Badge>)}
      {job.isInternship && <Badge tone="violet">Staj</Badge>}
      <Badge tone={eff === 'Passed' ? 'green' : eff === 'Rejected' ? 'red' : 'amber'}>{FILTER_TEXT[eff]}</Badge>
      {job.filterOverride && job.filterOverride !== 'Pending' && <Badge tone="amber">{OVERRIDE_TEXT[job.filterOverride]}</Badge>}
      {job.status !== 'Yeni' && <Badge tone="slate">{STATUS_TEXT[job.status]}</Badge>}
      {job.isLabeled && <Badge tone="green">Etiketli</Badge>}
    </span>
  )
}
