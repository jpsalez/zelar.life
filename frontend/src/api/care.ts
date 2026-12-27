import { forgetLostPatients } from '../offline/access.ts'
import { api, errorMessage, setAccessLostHandler } from './http.ts'
import { getCurrentUser, onUserChange } from './session.ts'

export type Role = 'caregiver' | 'responsible' | 'family'

type PatientItem = {
  id: string
  name: string
  roles: Role[]
  assistantOff: boolean
  consentRevoked: boolean
  deleteAt?: string // ISO; exclusão pedida, ainda dá para desfazer
  timeZone?: string // IANA, "America/Sao_Paulo"; o "hoje" e as horas são nele
}

export type Patient = PatientItem & { role: Role }

export const ROLE_LABELS: Record<Role, string> = {
  caregiver: 'Cuidador',
  responsible: 'Responsável',
  family: 'Familiar',
}

// Todo familiar também é cuidador; sem `family`, a pessoa é profissional.
export const describeWho = (roles: Role[]) =>
  `${roles.includes('family') ? 'Da família' : 'Profissional'}${
    roles.includes('responsible') ? ', organiza o cuidado' : ''
  }`

// Com papéis somados: quem organiza, quem é da família ou o profissional.
const mainRole = (roles: Role[]): Role =>
  (['responsible', 'family'] as const).find((role) => roles.includes(role)) ??
  'caregiver'

// `null` até a primeira resposta. Sempre um objeto novo a cada mudança.
type PatientList = { patients: Patient[] | null; error: string }

const EMPTY: PatientList = { patients: null, error: '' }
let list = EMPTY

const listeners = new Set<() => void>()

export function subscribePatients(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function setList(next: PatientList) {
  list = next
  listeners.forEach((listener) => listener())
}

export const getPatientList = () => list

export async function loadPatients() {
  const userId = getCurrentUser()?.id
  try {
    const items = await api<PatientItem[]>('/patients')
    const patients = items.map((item) => ({
      ...item,
      role: mainRole(item.roles),
    }))
    setList({ patients, error: '' })
    void forgetLostPatients(patients.map(({ id }) => id)).catch(() => {})
  } catch (error) {
    if (getCurrentUser()?.id !== userId) return
    setList({ patients: list.patients, error: errorMessage(error) })
  }
}

setAccessLostHandler(() => void loadPatients())
onUserChange(() => setList(EMPTY))

// Relatórios são do responsável e do familiar (spec 07); os papéis somam.
export const canReport = ({ roles }: Patient) =>
  roles.some((role) => role !== 'caregiver')

// Quem só cuida não cadastra paciente (spec 09).
export const canAddPatient = (patients: Patient[]) =>
  patients.length === 0 || patients.some(({ role }) => role === 'responsible')
