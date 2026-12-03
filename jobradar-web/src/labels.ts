import type { FilterStatus, JobItem, JobStatus } from './api'

// "Elendi" is only an application status (JobStatus); filter results use Uygun/Filtrelendi/Bekliyor.
export const FILTER_TEXT: Record<FilterStatus, string> = { Passed: 'Uygun', Rejected: 'Filtrelendi', Pending: 'Bekliyor' }
export const OVERRIDE_TEXT: Record<'Passed' | 'Rejected', string> = { Passed: 'Elle geçirildi', Rejected: 'Elle filtrelendi' }
export const STATUS_TEXT: Record<JobStatus, string> = { Yeni: 'Yeni', Ilgileniyorum: 'İlgileniyorum', Basvurdum: 'Başvurdum', Elendi: 'Elendi' }
export const STATUSES: JobStatus[] = ['Yeni', 'Ilgileniyorum', 'Basvurdum', 'Elendi']
// Order = keys 1-7 in the labeling screen (same as JobCategories.All on the API).
export const CATEGORIES = ['Backend/.NET', 'Frontend', 'Full-stack', 'AI/ML', 'Game', 'Embedded', 'Other']
export const LABEL_TARGET = 50

export const sourceBadge = (j: JobItem) => {
  const js = j.seenInSources.includes('JSearch'), li = j.seenInSources.includes('LinkedInEmail')
  return js && li ? ['JSearch', 'LinkedIn'] : li ? ['LinkedIn'] : ['JSearch']
}
