import { loadPatients } from './care.ts'
import { api, download } from './http.ts'
import { createOnce } from './intent.ts'

export type Address = { street: string; complement: string; city: string }

export type CoverageWindow = { days: number[]; from: string; to: string }

export type PatientProfile = {
  fullName: string
  nickname: string
  birthDate: string // "1942-05-03"
  address: Address
  healthPlan: { name: string; number: string } | null
  conditions: string[]
  allergies: string[]
  mobility: string
  personality: string
  coverage: CoverageWindow[]
  noCoverage: boolean // sem cuidador fixo: a Escala não tem horário vago
  routine: { wakeUp: string; meals: string; bedtime: string }
  version: number
}

// As refeições vêm do plano: na rotina só se mudam acordar e dormir.
export type ProfileChanges = Partial<
  Omit<PatientProfile, 'version' | 'routine'> & {
    routine: { wakeUp: string; bedtime: string }
  }
>

export type Consent = {
  givenAs: 'patient' | 'curator' | 'family'
  givenByName: string
  onBehalfOf: string
  givenAt: string
  version: string
  healthData: boolean
  photos: boolean
  aiProcessing: boolean
}

export type ConsentInput = Pick<
  Consent,
  'givenAs' | 'givenByName' | 'healthData' | 'photos' | 'aiProcessing'
> & { declaredLegitimacy: boolean }

export type NewPatientInput = Pick<
  PatientProfile,
  'fullName' | 'nickname' | 'birthDate' | 'address' | 'noCoverage'
>

export const formatAddress = ({ street, complement, city }: Address) =>
  [street, complement, city].filter(Boolean).join(', ')

const base = (patientId: string) => `/patients/${patientId}`

export const getProfile = (patientId: string) =>
  api<PatientProfile>(`${base(patientId)}/profile`)

export async function saveProfile(
  patientId: string,
  version: number,
  changes: ProfileChanges,
) {
  await api(`${base(patientId)}/profile`, {
    method: 'PATCH',
    body: { ...changes, version },
  })
  if (changes.nickname) await loadPatients()
}

export async function createPatient(
  identity: NewPatientInput,
  consent: ConsentInput,
) {
  const patient = await createOnce(
    `patient:${JSON.stringify([identity, consent])}`,
    (id) =>
      api<{ id: string }>('/patients', {
        method: 'POST',
        body: { ...identity, consent, id },
      }),
  )
  await loadPatients()
  return patient
}

// `null` quando o consentimento foi revogado.
export const getConsent = async (patientId: string) =>
  (await api<Consent | undefined>(`${base(patientId)}/consent`)) ?? null

export async function saveConsentChoices(
  patientId: string,
  choices: Pick<Consent, 'aiProcessing' | 'photos'>,
) {
  await api(`${base(patientId)}/consent`, { method: 'PATCH', body: choices })
  await loadPatients()
}

export const exportPatientData = async (patientId: string) =>
  (await download(`${base(patientId)}/export`)).blob

export async function requestPatientDeletion(
  patientId: string,
  confirmation: string,
) {
  await api(`${base(patientId)}/deletion`, {
    method: 'POST',
    body: { confirmation },
  })
  await loadPatients()
}

export async function undoPatientDeletion(patientId: string) {
  await api(`${base(patientId)}/deletion`, { method: 'DELETE' })
  await loadPatients()
}
