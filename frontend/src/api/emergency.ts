import {
  changeItems,
  getOutbox,
  type OutboxItem,
  putItem,
  whenLoaded,
} from '../offline/outbox.ts'
import { flush } from '../offline/sender.ts'
import { isRefusal, NetworkError } from './errors.ts'
import { api } from './http.ts'
import { withIntent } from './intent.ts'
import type { Contact } from './plan.ts'
import { getCurrentUser } from './session.ts'

export type EmergencyResponder = {
  name: string
  action: 'seen' | 'coming'
  at: string // ISO
}

export type EmergencyOutcome = 'resolved' | 'mistake'

// O que cada um pode fazer vem do servidor.
export type Emergency = {
  id: string // gerado no aparelho
  patientId: string
  reason: string
  source: 'button' | 'vitals' | 'assistant'
  triggeredBy: string
  startedAt: string
  rangAt: string // o último toque; um toque novo a traz de volta à tela
  closed?: { outcome: EmergencyOutcome; by: string; at: string }
  responders: EmergencyResponder[]
  notified?: { name: string; seenAt?: string }[] // a API antiga não manda
  isMine: boolean
  canRespond: boolean
  canClose: boolean
  canMarkMistake: boolean
  nobodyNotified?: boolean // não havia mais ninguém para receber o aviso
  unsent?: boolean // só neste aparelho: a família ainda não foi avisada
}

type Trigger = Pick<Emergency, 'id' | 'reason' | 'source' | 'startedAt'> & {
  closed?: { outcome: EmergencyOutcome; at: string }
}

export type EmergencySheetData = {
  address: string
  allergies: string[]
  medications: string[]
  contacts: Contact[]
}

const base = (patientId: string) => `/patients/${patientId}`

const TRIGGER_TIMEOUT_MS = 10_000

// A emergência disparada sem internet, como a vê quem disparou (spec 15).
function toUnsent({ patientId, payload }: OutboxItem): Emergency {
  const { id, reason, source, startedAt } = payload as Trigger
  return {
    id,
    patientId,
    reason,
    source,
    triggeredBy: getCurrentUser()?.name ?? '',
    startedAt,
    rangAt: startedAt,
    responders: [],
    isMine: true,
    canRespond: false,
    canClose: false,
    canMarkMistake: true,
    unsent: true,
  }
}

// A que espera envio: a ainda aberta ou a já encerrada no aparelho.
const queuedEmergency = (patientId: string, closed: boolean) =>
  getOutbox().items.find(
    (queued) =>
      queued.kind === 'emergency' &&
      queued.patientId === patientId &&
      queued.status === 'queued' &&
      Boolean((queued.payload as Trigger).closed) === closed,
  )

// A encerrada no aparelho ("Foi engano") cujo primeiro envio chegou não volta
// à tela: o reenvio, já na fila, a encerra no servidor.
export async function getActiveEmergency(patientId: string) {
  await whenLoaded()
  const item = queuedEmergency(patientId, false)
  const unsent = item && toUnsent(item)
  try {
    const active = await api<Emergency | undefined>(
      `${base(patientId)}/emergencies/active`,
    )
    const closing = queuedEmergency(patientId, true)
    const open = active?.id === closing?.id ? undefined : active
    return open ?? unsent ?? null
  } catch (error) {
    if (unsent && error instanceof NetworkError) return unsent
    throw error
  }
}

export const emergencyIntent = (patientId: string) => `emergency:${patientId}`

async function keepEmergency(patientId: string, payload: Trigger) {
  const item: OutboxItem = {
    id: payload.id,
    patientId,
    kind: 'emergency',
    title: 'Emergência',
    payload,
    occurredAt: payload.startedAt,
    createdAt: payload.startedAt,
    status: 'queued',
  }
  await putItem(item)
  void flush()
  return toUnsent(item)
}

// Avisa a família. Termina com uma emergência aberta ou com erro: o reenvio de
// um toque cuja resposta se perdeu pode voltar já encerrado, e então vale outro.
// Sem alcançar o servidor, a emergência vale no aparelho e o aviso sai pela
// fila, com o mesmo id (`messageId`, quando nasce de uma mensagem ao assistente).
export async function triggerEmergency(
  patientId: string,
  draft: Pick<Emergency, 'reason' | 'source'>,
  messageId?: string,
) {
  const send = () =>
    withIntent(emergencyIntent(patientId), async (id, startedAt) => {
      const body: Trigger = { ...draft, id: messageId ?? id, startedAt }
      try {
        return await api<Emergency>(`${base(patientId)}/emergencies`, {
          method: 'POST',
          body,
          deviceTime: true,
          signal: AbortSignal.timeout(TRIGGER_TIMEOUT_MS),
        })
      } catch (error) {
        if (isRefusal(error)) throw error
        return keepEmergency(patientId, body)
      }
    })
  let emergency = await send()
  if (emergency.closed) emergency = await send()
  if (emergency.closed) throw new Error('Não deu para avisar. Tente de novo.')
  return emergency
}

// Encerrada no aparelho antes de sair: chega ao servidor como informação.
// Não espera o envio em curso: se ele já levou a emergência aberta, o item
// fica e o reenvio leva o encerramento.
async function closeUnsent(id: string, outcome: EmergencyOutcome) {
  const closed = { outcome, at: new Date().toISOString() }
  const [item] = await changeItems([{ kind: 'emergency', id }], (queued) =>
    queued?.status === 'queued'
      ? { ...queued, payload: { ...(queued.payload as Trigger), closed } }
      : queued,
  )
  void flush()
  return item?.status === 'queued'
}

export const respondToEmergency = (
  { patientId, id }: Emergency,
  action: EmergencyResponder['action'],
) =>
  api<Emergency>(`${base(patientId)}/emergencies/${id}/responses`, {
    method: 'POST',
    body: { action },
  })

export async function closeEmergency(
  { patientId, id, unsent }: Emergency,
  outcome: EmergencyOutcome,
) {
  if (unsent && (await closeUnsent(id, outcome))) return
  await api(`${base(patientId)}/emergencies/${id}/close`, {
    method: 'POST',
    body: { outcome },
  })
}

export const getEmergencySheet = (patientId: string) =>
  api<EmergencySheetData>(`${base(patientId)}/emergency-sheet`)
