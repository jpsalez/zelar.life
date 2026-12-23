// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.
import { firstName, getCurrentUser } from './auth.ts'
import { addPatient, assertResponsible, updatePatient } from './care.ts'
import { addMember } from './people.ts'

export type Address = { street: string; complement: string; city: string }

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
  coverage: string
  routine: { wakeUp: string; meals: string; bedtime: string }
}

export type Consent = {
  givenAs: 'patient' | 'curator' | 'family'
  givenByName: string
  onBehalfOf: string
  givenAt: string
  version: string
  photos: boolean
  aiProcessing: boolean
}

export type ConsentInput = Omit<Consent, 'givenAt' | 'version' | 'onBehalfOf'>

const CONSENT_VERSION = '1.0'
const DELETION_DAYS = 7

const latency = () => new Promise((resolve) => setTimeout(resolve, 300))

const profiles: Record<string, PatientProfile> = {
  maria: {
    fullName: 'Maria Aparecida da Silva',
    nickname: 'Dona Maria',
    birthDate: '1942-05-03',
    address: {
      street: 'R. das Flores, 120',
      complement: 'Ap 32',
      city: 'São Paulo',
    },
    healthPlan: { name: 'Unimed', number: '0012345' },
    conditions: ['Hipertensão', 'Diabetes tipo 2'],
    allergies: ['Penicilina'],
    mobility: 'Anda com andador',
    personality:
      'Gosta de café sem açúcar e de ouvir rádio à tarde. Fica agitada à noite.',
    coverage: '24 h',
    routine: {
      wakeUp: '07:00',
      meals: '07:30, 12:00 e 19:30',
      bedtime: '22:00',
    },
  },
  jose: {
    fullName: 'José Carlos Pereira',
    nickname: 'Seu José',
    birthDate: '1947-09-12',
    address: { street: 'Av. Brasil, 45', complement: '', city: 'São Paulo' },
    healthPlan: null,
    conditions: ['Pressão alta'],
    allergies: [],
    mobility: 'Anda sem apoio, devagar',
    personality: 'Gosta de futebol e de conversar sobre a roça.',
    coverage: '12 h',
    routine: { wakeUp: '06:30', meals: '12:30 e 16:00', bedtime: '21:00' },
  },
}

const seedConsent = (givenByName: string, onBehalfOf: string): Consent => ({
  givenAs: 'family',
  givenByName,
  onBehalfOf,
  givenAt: '2026-12-01T10:00:00',
  version: CONSENT_VERSION,
  photos: false,
  aiProcessing: true,
})

const consents: Record<string, Consent> = {
  maria: seedConsent('Carla Souza', 'Dona Maria'),
  jose: seedConsent('Rui Pereira', 'Seu José'),
}

export const formatAddress = ({ street, complement, city }: Address) =>
  [street, complement, city].filter(Boolean).join(', ')

export async function getProfile(patientId: string) {
  await latency()
  const profile = profiles[patientId]
  if (!profile) throw new Error('Você não tem acesso a este paciente.')
  return profile
}

export async function saveProfile(
  patientId: string,
  fields: Partial<PatientProfile>,
) {
  await latency()
  assertResponsible(patientId)
  profiles[patientId] = { ...profiles[patientId], ...fields }
  if (fields.nickname) updatePatient(patientId, { name: fields.nickname })
}

export async function createPatient(
  identity: Pick<
    PatientProfile,
    'fullName' | 'nickname' | 'birthDate' | 'address'
  >,
  consent: ConsentInput,
) {
  await latency()
  const patient = addPatient(identity.nickname)
  updatePatient(patient.id, { assistantOff: !consent.aiProcessing })
  profiles[patient.id] = {
    ...identity,
    healthPlan: null,
    conditions: [],
    allergies: [],
    mobility: '',
    personality: '',
    coverage: '',
    routine: { wakeUp: '', meals: '', bedtime: '' },
  }
  consents[patient.id] = {
    ...consent,
    onBehalfOf: identity.nickname,
    givenAt: new Date().toISOString(),
    version: CONSENT_VERSION,
  }
  const user = getCurrentUser()
  addMember(patient.id, {
    id: user ? firstName(user).toLowerCase() : 'me',
    name: user?.name ?? 'Você',
    relation: 'Família',
    phone: user?.phone ?? '',
    roles: ['responsible'],
    isYou: true,
  })
  return patient
}

export async function getConsent(patientId: string) {
  await latency()
  assertResponsible(patientId)
  return consents[patientId]
}

export async function saveConsentChoices(
  patientId: string,
  choices: Pick<Consent, 'aiProcessing' | 'photos'>,
) {
  await latency()
  assertResponsible(patientId)
  consents[patientId] = { ...consents[patientId], ...choices }
  updatePatient(patientId, { assistantOff: !choices.aiProcessing })
}

export async function exportPatientData(patientId: string) {
  await latency()
  assertResponsible(patientId)
  const data = {
    profile: profiles[patientId],
    consent: consents[patientId],
  }
  return new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' })
}

export async function requestPatientDeletion(patientId: string) {
  await latency()
  assertResponsible(patientId)
  const deleteAt = new Date()
  deleteAt.setDate(deleteAt.getDate() + DELETION_DAYS)
  updatePatient(patientId, { deleteAt: deleteAt.toISOString() })
}

export async function undoPatientDeletion(patientId: string) {
  await latency()
  assertResponsible(patientId)
  updatePatient(patientId, { deleteAt: undefined })
}
