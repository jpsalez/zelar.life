// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.
import { firstName, getCurrentUser } from './auth.ts'
import { getPatients } from './care.ts'
import { formatAddress, getProfile } from './patient.ts'
import { type Contact, getPlan } from './plan.ts'

export type EmergencyResponder = {
  name: string
  action: 'seen' | 'coming'
  at: string // ISO
}

export type EmergencyOutcome = 'resolved' | 'mistake'

export type Emergency = {
  id: string // gerado no aparelho
  patientId: string
  reason: string
  source: 'button' | 'vitals' | 'assistant'
  triggeredBy: string
  startedAt: string
  receivedAt?: string
  responders: EmergencyResponder[]
  escalatedAt?: string // ligação ou SMS após 2 min
  closed?: { outcome: EmergencyOutcome; by: string; at: string }
}

export type EmergencySheetData = {
  address: string
  allergies: string[]
  medications: string[]
  contacts: Contact[]
}

const emergencies = new Map<string, Emergency>()

const networkDelay = () => new Promise((resolve) => setTimeout(resolve, 300))
const me = () => firstName(getCurrentUser() ?? { name: '' })

function findEmergency(id: string) {
  const emergency = [...emergencies.values()].find((item) => item.id === id)
  if (!emergency) throw new Error('Emergência não encontrada.')
  return emergency
}

function save(emergency: Emergency) {
  emergencies.set(emergency.patientId, emergency)
  return emergency
}

export async function getActiveEmergency(patientId: string) {
  await networkDelay()
  const emergency = emergencies.get(patientId)
  return emergency && !emergency.closed ? emergency : null
}

export async function triggerEmergency(
  patientId: string,
  draft: Pick<Emergency, 'id' | 'reason' | 'source' | 'startedAt'>,
) {
  await networkDelay()
  return save({ ...draft, patientId, triggeredBy: me(), responders: [] })
}

export async function respondToEmergency(
  id: string,
  action: EmergencyResponder['action'],
) {
  await networkDelay()
  const emergency = findEmergency(id)
  const others = emergency.responders.filter(({ name }) => name !== me())
  const response = { name: me(), action, at: new Date().toISOString() }
  return save({ ...emergency, responders: [...others, response] })
}

export const isMyEmergency = ({ triggeredBy }: Emergency) =>
  triggeredBy === me()

// Quem disparou desfaz o próprio engano, com ou sem turno.
export const canMarkMistake = (emergency: Emergency) =>
  isMyEmergency(emergency) || canCloseEmergency(emergency)

// Quem atendeu; o responsável, mesmo sem ninguém ter atendido.
export function canCloseEmergency(emergency: Emergency) {
  const patient = getPatients().find(({ id }) => id === emergency.patientId)
  return (
    patient?.role === 'responsible' ||
    emergency.responders.some(({ name }) => name === me())
  )
}

export async function closeEmergency(id: string, outcome: EmergencyOutcome) {
  await networkDelay()
  const emergency = findEmergency(id)
  const allowed = outcome === 'mistake' ? canMarkMistake : canCloseEmergency
  if (!allowed(emergency)) {
    throw new Error('Só quem atendeu ou o responsável pode encerrar.')
  }
  const closed = { outcome, by: me(), at: new Date().toISOString() }
  return save({ ...emergency, closed })
}

export async function getEmergencySheet(
  patientId: string,
): Promise<EmergencySheetData> {
  const [{ address, allergies }, { medications, contacts }] = await Promise.all(
    [getProfile(patientId), getPlan(patientId)],
  )
  return {
    address: formatAddress(address),
    allergies,
    medications: medications
      .filter(({ status }) => status === 'active')
      .map(({ name, strength }) => `${name} ${strength}`),
    contacts,
  }
}
