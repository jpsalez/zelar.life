// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.

export type Role = 'caregiver' | 'responsible' | 'family'

export type Patient = {
  id: string
  name: string
  role: Role
  deleteAt?: string // ISO; exclusão pedida, ainda dá para desfazer
  assistantOff?: boolean // consentimento sem IA
}

export const ROLE_LABELS: Record<Role, string> = {
  caregiver: 'Cuidador',
  responsible: 'Familiar responsável',
  family: 'Familiar',
}

// Sempre um array novo a cada mudança, para quem desenha a lista perceber.
let patients: Patient[] = [
  { id: 'maria', name: 'Dona Maria', role: 'responsible' },
  { id: 'jose', name: 'Seu José', role: 'caregiver' },
]

const listeners = new Set<() => void>()

export function subscribePatients(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function setPatients(next: Patient[]) {
  patients = next
  listeners.forEach((listener) => listener())
}

export function getPatients() {
  return patients
}

export function assertResponsible(patientId: string) {
  const patient = patients.find(({ id }) => id === patientId)
  if (patient?.role !== 'responsible') {
    throw new Error('Só o familiar responsável pode fazer isso.')
  }
}

// Quem só cuida não cadastra paciente (spec 09).
export const canAddPatient = (list: Patient[]) =>
  list.length === 0 || list.some(({ role }) => role === 'responsible')

export function addPatient(name: string) {
  const patient: Patient = {
    id: crypto.randomUUID(),
    name,
    role: 'responsible',
  }
  setPatients([...patients, patient])
  return patient
}

export function updatePatient(id: string, fields: Partial<Patient>) {
  setPatients(
    patients.map((patient) =>
      patient.id === id ? { ...patient, ...fields } : patient,
    ),
  )
}

export function removePatient(id: string) {
  setPatients(patients.filter((patient) => patient.id !== id))
}
