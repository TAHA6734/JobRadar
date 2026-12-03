import type { FilterStatus, JobItem, JobStatus } from './api'

// "Elendi" is only an application status (JobStatus); filter results use Uygun/Filtrelendi/Bekliyor.
export const FILTER_TEXT: Record<FilterStatus, string> = { Passed: 'Uygun', Rejected: 'Filtrelendi', Pending: 'Bekliyor' }
export const OVERRIDE_TEXT: Record<'Passed' | 'Rejected', string> = { Passed: 'Elle geçirildi', Rejected: 'Elle filtrelendi' }
export const STATUS_TEXT: Record<JobStatus, string> = { Yeni: 'Yeni', Ilgileniyorum: 'İlgileniyorum', Basvurdum: 'Başvurdum', Elendi: 'Elendi' }
export const STATUSES: JobStatus[] = ['Yeni', 'Ilgileniyorum', 'Basvurdum', 'Elendi']
// Order = keys 1-9 in the labeling screen (same as JobCategories.All on the API).
export const CATEGORIES = ['Backend/.NET', 'Frontend', 'Full-stack', 'AI/ML', 'Data', 'Cloud/DevOps', 'Game', 'Embedded', 'Genel Yazılım']
export const LABEL_TARGET = 50

export const sourceBadge = (j: JobItem) => {
  const js = j.seenInSources.includes('JSearch'), li = j.seenInSources.includes('LinkedInEmail')
  return js && li ? ['JSearch', 'LinkedIn'] : li ? ['LinkedIn'] : ['JSearch']
}

export const SORT_TEXT = { fitScore: 'Sıra: puana göre' }
export const LLM_TEXT = {
  fit: 'Uygunluk puanı', summary: 'Özet', reasoning: 'Gerekçe', tech: 'Teknolojiler', none: 'Henüz sınıflandırılmadı',
  noDescription: 'Açıklama olmadan (yalnızca başlık ve şirket) değerlendirildi', newGradYes: 'Yeni mezuna uygun', newGradNo: 'Yeni mezuna uygun değil',
}
export const NON_SOFTWARE_TEXT = 'Yazılım dışı'
export const CONFIDENCE_TEXT: Record<string, string> = { low: 'düşük güven', medium: 'orta güven', high: 'yüksek güven' }
export const SOFTWARE_TEXT = 'Yazılım işi'
export const CATEGORY_HEADING = { software: 'Kategori', nonSoftware: 'En yakın alan' }
