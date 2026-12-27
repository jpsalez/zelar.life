import { api, download, hasCode } from './http.ts'
import { withIntent } from './intent.ts'

export type PendingDecision = {
  pendingId: string
  decision: 'pass' | 'wontDo'
  reason?: string
}

export type Pending = {
  id: string
  title: string
  dueAt: string
  kind: 'task' | 'question'
  decision?: PendingDecision
}

export type HandoffChange = {
  id: string
  description: string
  medication: boolean
  effectiveFrom: string
}

// Gravado por quem entrega; `seconds` vem do aparelho (o WebM não informa).
export type HandoffAudio = { id: string; seconds: number; createdAt: string }

// O que a pessoa falou ao agente durante o turno e ele guardou em texto.
export type HandoffNote = { id: string; text: string; createdAt: string }

export type Handoff = {
  id: string
  from: string
  to: string | null // null: vai para o responsável
  shiftStart: string
  shiftEnd: string
  summary: string
  originalSummary?: string // só o responsável recebe
  summaryEditedBy?: string
  note?: string
  audios?: HandoffAudio[] // a API antiga não manda
  notes?: HandoffNote[] // idem
  pending: Pending[]
  planChanges: HandoffChange[]
  upcoming: { time: string; title: string }[]
  readAt?: string
  closedBy?: string
  closedBySystem: boolean
}

export type HandoffInput = {
  summary?: string // só quando a pessoa mudou
  note?: string
  decisions?: PendingDecision[]
}

const base = (patientId: string) => `/patients/${patientId}`
const UPLOAD_TIMEOUT_MS = 60_000

// `null`: ainda não há passagem (primeiro turno).
export const getHandoffToReceive = async (patientId: string) =>
  (await api<Handoff | undefined>(`${base(patientId)}/handoffs/to-receive`)) ??
  null

export const getHandoffDraft = (patientId: string) =>
  api<Handoff>(`${base(patientId)}/handoffs/draft`)

export const getAiSummary = async (patientId: string) =>
  (
    await api<{ summary: string }>(
      `${base(patientId)}/handoffs/draft/ai-summary`,
      { method: 'POST' },
    )
  ).summary

export const confirmHandoffRead = (patientId: string, handoffId: string) =>
  withIntent(`read:${handoffId}`, (_, at) =>
    api(`${base(patientId)}/handoffs/${handoffId}/read`, {
      method: 'POST',
      body: { readAt: at },
    }),
  )

// Encerra o turno e envia a passagem numa chamada só.
export const postShiftEnd = (
  patientId: string,
  { id, ...body }: { id: string } & Record<string, unknown>,
) =>
  api<{ handoff: Handoff | null }>(`${base(patientId)}/shifts/${id}/end`, {
    method: 'POST',
    body,
    deviceTime: true,
  })

// O turno de outra pessoa, que o responsável encerra na hora.
export const closeShift = (patientId: string, shiftId: string) =>
  withIntent(`end:${shiftId}`, (id, at) =>
    postShiftEnd(patientId, {
      id: shiftId,
      endedAt: at,
      createdAt: at,
      handoff: { id },
    }),
  )

const shiftPath = (patientId: string, shiftId: string) =>
  `${base(patientId)}/shifts/${shiftId}`

// O id é do aparelho: reenviar não grava duas vezes.
export function uploadAudio(
  patientId: string,
  shiftId: string,
  { id, seconds, createdAt, blob }: HandoffAudio & { blob: Blob },
) {
  const form = new FormData()
  form.set('audio', blob)
  form.set('seconds', String(seconds))
  form.set('createdAt', createdAt)
  return api(`${shiftPath(patientId, shiftId)}/audios/${id}`, {
    method: 'PUT',
    body: form,
    signal: AbortSignal.timeout(UPLOAD_TIMEOUT_MS),
  })
}

export const deleteAudio = (patientId: string, shiftId: string, id: string) =>
  api(`${shiftPath(patientId, shiftId)}/audios/${id}`, {
    method: 'DELETE',
    signal: AbortSignal.timeout(UPLOAD_TIMEOUT_MS),
  })

export const deleteNote = (patientId: string, shiftId: string, id: string) =>
  api(`${shiftPath(patientId, shiftId)}/notes/${id}`, { method: 'DELETE' })

export const downloadAudio = async (patientId: string, audioId: string) =>
  (await download(`${base(patientId)}/handoff-audios/${audioId}`)).blob

// `null` para quem não pode ver as passagens.
export async function listHandoffs(patientId: string, cursor?: string) {
  const query = cursor ? `?cursor=${cursor}` : ''
  try {
    return await api<{ items: Handoff[]; nextCursor: string | null }>(
      `${base(patientId)}/handoffs${query}`,
    )
  } catch (error) {
    if (hasCode(error, 'forbidden')) return null
    throw error
  }
}
