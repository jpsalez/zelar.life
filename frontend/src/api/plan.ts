import { api } from './http.ts'
import { createOnce } from './intent.ts'

export type Days =
  | { kind: 'every_day' }
  | { kind: 'weekdays'; days: number[] } // 0 = domingo
  | { kind: 'every_n_days'; every: number; from: string }
  | { kind: 'once'; date: string } // só em rotina

export type Schedule =
  | { kind: 'fixed'; times: string[] } // "08:00"
  | { kind: 'interval'; everyHours: number; startsAt: string }
  | {
      kind: 'as_needed'
      reason: string
      minIntervalHours: number
      maxPerDay: number
    }

export type MedicationForm =
  'tablet' | 'capsule' | 'drops' | 'ml' | 'sachet' | 'patch' | 'ointment'
export type MedicationRoute =
  'oral' | 'topical' | 'inhaled' | 'sublingual' | 'injectable'
export type Condition = 'none' | 'fasting' | 'before_meal' | 'after_meal'

type PlanItemFields = {
  id: string
  status: 'active' | 'suspended'
  suspendedReason?: string
  createdAt: string
  effectiveFrom: string
  version: number
}

// A mudança agendada, que ainda não vale.
type Upcoming<T> = { upcoming?: Omit<T, keyof Scheduled> }
type Scheduled = { id: string; createdAt: string; version: number }

type MedicationData = {
  name: string
  strength: string
  form: MedicationForm
  amount: number
  route: MedicationRoute
  schedule: Schedule
  days: Days
  condition: Condition
  duration: { kind: 'continuous' } | { kind: 'period'; until: string }
  lateToleranceMinutes: number
  prescribedBy?: string
  notes?: string
}

export type Medication = PlanItemFields &
  MedicationData &
  Upcoming<PlanItemFields & MedicationData>

export type RoutineType =
  | 'meal'
  | 'bath'
  | 'hygiene'
  | 'vitals'
  | 'exercise'
  | 'hydration'
  | 'repositioning'
  | 'diaper'
  | 'walk'
  | 'other'
export type VitalKind =
  'pressure' | 'glucose' | 'saturation' | 'temperature' | 'weight'
// Faixa crítica de uma medida. Na pressão, `max` é a máxima e `diastolic` a
// mínima (180 por 110).
export type Limits = { min?: number; max?: number; diastolic?: number }

type RoutineData = {
  type: RoutineType
  name: string
  timing:
    | { kind: 'fixed'; time: string }
    | { kind: 'window'; from: string; to: string }
  recurrence: Days
  instructions?: string
  lateToleranceMinutes: number
  vitals?: {
    measure: VitalKind[]
    critical: Partial<Record<VitalKind, Limits>>
  }
}

export type Routine = PlanItemFields &
  RoutineData &
  Upcoming<PlanItemFields & RoutineData> & {
    canEdit?: boolean // só na de um dia: quem criou ou o responsável
  }

export type CareNote = {
  id: string
  kind: 'restriction' | 'protocol'
  title: string
  text: string
  version: number
}
export type CareNoteInput = Omit<CareNote, 'id' | 'version'>
export type Contact = {
  id: string
  kind: 'family' | 'doctor' | 'emergency' | 'health_plan' | 'pharmacy'
  name: string
  phone: string
  note?: string
  version: number
}
export type ContactInput = Omit<Contact, 'id' | 'version'>
export type HistoryEntry = {
  id: string
  at: string // ISO
  by: string
  what: string
  before?: string
  after?: string
  reason?: string
}
export type CarePlan = {
  planVersion: number
  medications: Medication[]
  routines: Routine[]
  notes: CareNote[]
  contacts: Contact[]
}

export type MedicationInput = MedicationData
export type RoutineInput = RoutineData
export type PlanItemRef = {
  kind: 'medication' | 'routine'
  id: string
  version: number
}

// O que a foto da receita leu: o que não deu para ler vem nulo ou vazio.
type Read = Omit<MedicationInput, 'lateToleranceMinutes'>
export type PrescriptionItem = {
  [Key in keyof Read]: Key extends 'name' | 'strength' | 'schedule'
    ? Read[Key]
    : Read[Key] | null
}

export type SaveOptions = {
  effectiveFrom: string
  confirmAllergy?: boolean
}

// Valores padrão; temperatura e peso não têm padrão.
export const DEFAULT_LIMITS: Partial<Record<VitalKind, Limits>> = {
  pressure: { max: 180, diastolic: 110 },
  glucose: { min: 54, max: 300 },
  saturation: { min: 90 },
}

const DAY_MS = 24 * 60 * 60 * 1000
const MAX_PHOTO_BYTES = 5 * 1024 * 1024

export const isMedication = (item: Medication | Routine): item is Medication =>
  'strength' in item

export const planItemTitle = (item: Medication | Routine) =>
  isMedication(item) ? `${item.name} ${item.strength}`.trim() : item.name

export const canDeletePlanItem = (item: Medication | Routine) =>
  Date.now() - new Date(item.createdAt).getTime() < DAY_MS

export const planItemRef = (item: Medication | Routine): PlanItemRef => ({
  kind: isMedication(item) ? 'medication' : 'routine',
  id: item.id,
  version: item.version,
})

const base = (patientId: string) => `/patients/${patientId}`
const itemsPath = (patientId: string, kind: PlanItemRef['kind']) =>
  `${base(patientId)}/plan/${kind}s`

export const getPlan = (patientId: string) =>
  api<CarePlan>(`${base(patientId)}/plan`)

export const HISTORY_PAGE = 50

// Do mais novo para o mais antigo; `cursor` é o id da última já mostrada.
export const getPlanHistory = (patientId: string, cursor?: string) =>
  api<HistoryEntry[]>(
    `${base(patientId)}/plan/history${cursor ? `?cursor=${cursor}` : ''}`,
  )

type SavedItem = { id: string; version: number }

// Cria o item ou, com `current`, muda o que está na tela.
function saveItem(
  path: string,
  input: MedicationInput | RoutineInput,
  options: SaveOptions,
  current?: Medication | Routine,
) {
  return current
    ? api<SavedItem>(`${path}/${current.id}`, {
        method: 'PUT',
        body: { input, version: current.version, ...options },
      })
    : createOnce(`${path}:${JSON.stringify(input)}`, (id) =>
        api<SavedItem>(path, {
          method: 'POST',
          body: { id, input, ...options },
        }),
      )
}

export const saveMedication = (
  patientId: string,
  input: MedicationInput,
  options: SaveOptions,
  current?: Medication,
) => saveItem(itemsPath(patientId, 'medication'), input, options, current)

export const saveRoutine = (
  patientId: string,
  input: RoutineInput,
  options: SaveOptions,
  current?: Routine,
) => saveItem(itemsPath(patientId, 'routine'), input, options, current)

export const suspendPlanItem = (
  patientId: string,
  { kind, id, version }: PlanItemRef,
  reason: string,
  effectiveFrom: string,
) =>
  api(`${itemsPath(patientId, kind)}/${id}/suspend`, {
    method: 'POST',
    body: { reason, version, effectiveFrom },
  })

export const reactivatePlanItem = (
  patientId: string,
  { kind, id, version }: PlanItemRef,
) =>
  api(`${itemsPath(patientId, kind)}/${id}/reactivate`, {
    method: 'POST',
    body: { version },
  })

export const deletePlanItem = (
  patientId: string,
  { kind, id, version }: PlanItemRef,
) =>
  api(`${itemsPath(patientId, kind)}/${id}?version=${version}`, {
    method: 'DELETE',
  })

// Contatos e cuidados: o mesmo caminho de criar, mudar e apagar.
function saveEntry(
  path: string,
  input: ContactInput | CareNoteInput,
  current?: Contact | CareNote,
) {
  return current
    ? api(`${path}/${current.id}`, {
        method: 'PUT',
        body: { ...input, version: current.version },
      })
    : createOnce(`${path}:${JSON.stringify(input)}`, (id) =>
        api(path, { method: 'POST', body: { ...input, id } }),
      )
}

const deleteEntry = (path: string, { id, version }: Contact | CareNote) =>
  api(`${path}/${id}?version=${version}`, { method: 'DELETE' })

export const saveContact = (
  patientId: string,
  input: ContactInput,
  current?: Contact,
) => saveEntry(`${base(patientId)}/contacts`, input, current)

export const deleteContact = (patientId: string, contact: Contact) =>
  deleteEntry(`${base(patientId)}/contacts`, contact)

export const saveCareNote = (
  patientId: string,
  input: CareNoteInput,
  current?: CareNote,
) => saveEntry(`${base(patientId)}/plan/care-notes`, input, current)

export const deleteCareNote = (patientId: string, note: CareNote) =>
  deleteEntry(`${base(patientId)}/plan/care-notes`, note)

export async function readPrescription(patientId: string, photo: File) {
  if (photo.size > MAX_PHOTO_BYTES) {
    throw new Error('A foto passa de 5 MB. Tente outra, menor.')
  }
  const form = new FormData()
  form.set('photo', photo)
  return api<PrescriptionItem[]>(
    `${base(patientId)}/plan/prescription-readings`,
    { method: 'POST', body: form },
  )
}
