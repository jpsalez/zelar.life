import { api } from './http.ts'
import { withIntent } from './intent.ts'
import type { Contact } from './plan.ts'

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
  isMine: boolean
  canRespond: boolean
  canClose: boolean
  canMarkMistake: boolean
}

export type EmergencySheetData = {
  address: string
  allergies: string[]
  medications: string[]
  contacts: Contact[]
}

const base = (patientId: string) => `/patients/${patientId}`

export const getActiveEmergency = async (patientId: string) =>
  (await api<Emergency | undefined>(`${base(patientId)}/emergencies/active`)) ??
  null

export const emergencyIntent = (patientId: string) => `emergency:${patientId}`

// Avisa a família. Termina com uma emergência aberta ou com erro: o reenvio de
// um toque cuja resposta se perdeu pode voltar já encerrado, e então vale outro.
export async function triggerEmergency(
  patientId: string,
  draft: Pick<Emergency, 'reason' | 'source'>,
) {
  const send = () =>
    withIntent(emergencyIntent(patientId), (id, startedAt) =>
      api<Emergency>(`${base(patientId)}/emergencies`, {
        method: 'POST',
        body: { ...draft, id, startedAt },
        deviceTime: true,
      }),
    )
  let emergency = await send()
  if (emergency.closed) emergency = await send()
  if (emergency.closed) throw new Error('Não deu para avisar. Tente de novo.')
  return emergency
}

export const respondToEmergency = (
  { patientId, id }: Emergency,
  action: EmergencyResponder['action'],
) =>
  api<Emergency>(`${base(patientId)}/emergencies/${id}/responses`, {
    method: 'POST',
    body: { action },
  })

export const closeEmergency = (
  { patientId, id }: Emergency,
  outcome: EmergencyOutcome,
) =>
  api(`${base(patientId)}/emergencies/${id}/close`, {
    method: 'POST',
    body: { outcome },
  })

export const getEmergencySheet = (patientId: string) =>
  api<EmergencySheetData>(`${base(patientId)}/emergency-sheet`)
