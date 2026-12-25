import type { Account } from './accounts.ts'
import { api, download, hasCode } from './http.ts'
import { withIntent } from './intent.ts'

export type ReportType = 'doctor' | 'family' | 'care' | 'incidents'

export type ReportDraft = {
  type: ReportType
  from: string // "2026-12-01"; as duas datas entram
  to: string
  withoutAi: boolean
  allowIncomplete: boolean
}

export type ReportSummary = {
  id: string
  type: ReportType
  from: string
  to: string
  generatedBy: string
  generatedAt: string
  reviewedAt?: string | null
  linkExpiresAt?: string | null
}

export type ReportSentence = {
  id: string
  text: string
  sources: string[]
  originalText?: string
  editedBy?: string
  removed: boolean
}

export type ChartPoint = { at: string; value: number; outOfRange: boolean }

export type ReportChart = {
  measure: string
  label: string
  normal?: [number, number] | null // o peso não tem
  points: ChartPoint[]
}

export type ReportBlock = {
  key: string
  title: string
  facts: { label: string; value: string }[]
  items: { at: string; text: string; by: string }[]
  charts: ReportChart[]
  quotes: {
    at: string
    text: string
    involved?: string | null
    by: string
    sources: string[]
  }[]
  sentences: ReportSentence[]
}

export type Report = ReportSummary & {
  patientId: string
  header: {
    name: string
    age: number
    conditions: string[]
    allergies: string[]
  }
  blocks: ReportBlock[]
  questions: string[]
  noteIds: string[]
  withoutAi: boolean
  incomplete: boolean
  version: number
  reviewedBy?: string | null
  reviewedAt?: string | null
  link?: { url: string; expiresAt: string } | null // só o ativo
}

export type SourceRecord = {
  id: string
  at: string
  by: string
  description: string
}

const RETRY_MS = 5000

const base = (patientId: string) => `/patients/${patientId}/reports`
const one = (reportId: string) => `/reports/${reportId}`

export const listReports = (patientId: string) =>
  api<ReportSummary[]>(base(patientId))

export const generateReport = (
  patientId: string,
  draft: ReportDraft,
  signal: AbortSignal,
  onId: (id: string) => void, // para saber, ao cancelar, se ele já foi gravado
) =>
  withIntent(`report:${patientId}:${JSON.stringify(draft)}`, async (id) => {
    onId(id)
    const post = () =>
      api<Report>(base(patientId), {
        method: 'POST',
        body: { id, ...draft },
        signal,
      })
    for (;;) {
      try {
        return await post()
      } catch (error) {
        // O mesmo pedido ainda está sendo gerado: espera e pergunta de novo.
        if (!hasCode(error, 'in_progress')) throw error
      }
      await new Promise((resolve) => setTimeout(resolve, RETRY_MS))
      signal.throwIfAborted()
    }
  })

export const getReport = (reportId: string) => api<Report>(one(reportId))

export const getSources = (reportId: string, ids: string[]) =>
  api<SourceRecord[]>(`${one(reportId)}/sources`, {
    method: 'POST',
    body: { ids },
  })

export const listSelectableAccounts = (reportId: string) =>
  api<Account[]>(`${one(reportId)}/selectable-accounts`)

type SentenceChange = { text: string } | { removed: boolean }

export const changeSentence = (
  { id, version }: Report,
  sentenceId: string,
  change: SentenceChange,
) =>
  api<Report>(`${one(id)}/sentences/${sentenceId}`, {
    method: 'PUT',
    body: { ...change, version },
  })

export const setQuestions = ({ id, version }: Report, questions: string[]) =>
  api<Report>(`${one(id)}/questions`, {
    method: 'PUT',
    body: { questions, version },
  })

export const setAccounts = ({ id, version }: Report, accountIds: string[]) =>
  api<Report>(`${one(id)}/accounts`, {
    method: 'PUT',
    body: { accountIds, version },
  })

export const confirmReview = ({ id, version }: Report) =>
  api<Report>(`${one(id)}/review`, { method: 'POST', body: { version } })

export const downloadPdf = (reportId: string) =>
  download(`${one(reportId)}/pdf`)

export const createLink = (reportId: string) =>
  api<Report>(`${one(reportId)}/link`, { method: 'POST' })

export const revokeLink = (reportId: string) =>
  api<Report>(`${one(reportId)}/link`, { method: 'DELETE' })
