import { atClock } from '../utils/date.ts'
import { api } from './http.ts'
import { withIntent } from './intent.ts'

export type RecordType =
  | 'medication'
  | 'meal'
  | 'bath'
  | 'vitals'
  | 'exercise'
  | 'sleep'
  | 'incident'
  | 'mood'
  | 'hygiene'
  | 'hydration'
  | 'repositioning'
  | 'diaper'
  | 'walk'
  | 'other'

export type RecordStatus = 'done' | 'partial' | 'notDone' | 'notObserved'

// Na tela, a situação junta o que o servidor disse com o atraso.
export type TaskStatus = 'pending' | 'late' | 'done' | 'doneLate' | 'skipped'

export type MedicationData = {
  type: 'medication'
  dose: string
}
export type MealData = {
  type: 'meal'
  food: string
  accepted: 'all' | 'threeQuarters' | 'half' | 'quarter'
  fluidsMl: number
}
export type BathData = {
  type: 'bath'
  kind: 'shower' | 'bed' | 'seat'
  skin?: string
}
export type VitalsData = {
  type: 'vitals'
  systolic?: number
  diastolic?: number
  glucose?: number
  temperature?: number
  saturation?: number
  weight?: number
}
export type ExerciseData = {
  type: 'exercise'
  minutes?: number
  reaction?: string
}
export type SleepData = { type: 'sleep'; hours: number; wakeUps: number }
export type IncidentData = {
  type: 'incident'
  category: 'fall' | 'unwell' | 'other'
  description: string
  severity: 'mild' | 'moderate' | 'severe'
  actionTaken?: string
}
export type MoodData = {
  type: 'mood'
  mood: 'cheerful' | 'normal' | 'down' | 'confused' | 'agitated'
}
// Sem campos: só se marca se foi feito.
export type PlainData = {
  type: 'hygiene' | 'hydration' | 'repositioning' | 'diaper' | 'walk' | 'other'
}

export type RecordData =
  | MedicationData
  | MealData
  | BathData
  | VitalsData
  | ExerciseData
  | SleepData
  | IncidentData
  | MoodData
  | PlainData

export type CareRecord = {
  id: string
  patientId: string
  taskId?: string
  status: RecordStatus
  reason?: string // o porquê, quando não foi feito
  at: string // ISO: hora em que aconteceu
  createdAt: string
  note?: string // observação opcional, em qualquer registro
  overLimitReason?: string // "se necessário" fora do intervalo ou do máximo
  by: { name: string; via: 'form' | 'assistant' | 'system' }
  offShift: boolean // "fora do turno"
  byFamily: boolean // "registrado por familiar"
  data: RecordData
  version: number
  corrections: {
    name: string
    at: string
    reason: string
    before: { data: RecordData }
  }[]
}

export type Task = {
  id: string
  kind: 'medication' | 'routine' | 'asNeeded'
  recordType: RecordType
  title: string // "Losartana 50 mg"
  time?: string // "HH:mm", ou início da janela; "se necessário" não tem
  windowEnd?: string // fim da janela (banho 09:00–10:00)
  lateToleranceMinutes: number
  planVersion: number
  date: string // o dia da tarefa, no fuso do paciente
  status: TaskStatus
  record?: CareRecord
  asNeeded?: AsNeededState
}

export type AsNeededState = {
  takenLast24h: number
  maxPerDay: number
  minIntervalHours: number
  availableFrom?: string // ISO: fim do intervalo mínimo
}

// Um registro do dia fora da régua: "se necessário" ou "Outro registro".
export type ExtraRecord = { record: CareRecord; taskTitle?: string }

export type RecordDraft = Pick<
  CareRecord,
  'taskId' | 'at' | 'data' | 'reason' | 'note' | 'overLimitReason'
> & {
  id: string // nasce uma vez por intenção; o reenvio repete
  status: RecordStatus
  planVersion?: number
  correctionReason?: string // obrigatório ao corrigir
  confirmDuplicate?: boolean
}

export type VitalsRange = {
  normal: [number, number]
  critical?: [number | null, number | null]
}

type ServerTask = Omit<Task, 'status' | 'date'> & {
  status: 'pending' | RecordStatus
  late: boolean
}

const LATE_AFTER_MS = 2 * 60_000

// Lançado bem depois da hora em que aconteceu.
export const recordedLate = ({ at, createdAt }: CareRecord) =>
  new Date(createdAt).getTime() - new Date(at).getTime() > LATE_AFTER_MS

export const isSkipped = ({ status }: { status: RecordStatus }) =>
  status === 'notDone' || status === 'notObserved'

export function isPastTolerance({
  date,
  time,
  windowEnd,
  lateToleranceMinutes,
  record,
}: Omit<Task, 'status'>) {
  if (!record || !time) return false
  // Instantes, e não minutos do dia: a das 23:30 pode ser dada já no outro dia.
  const limit =
    atClock(windowEnd ?? time, date).getTime() + lateToleranceMinutes * 60_000
  return Date.parse(record.at) >= limit + 60_000
}

function statusOf(task: ServerTask & Pick<Task, 'date'>): TaskStatus {
  if (task.status === 'pending') return task.late ? 'late' : 'pending'
  if (isSkipped({ status: task.status })) return 'skipped'
  return isPastTolerance(task) ? 'doneLate' : 'done'
}

const base = (patientId: string) => `/patients/${patientId}`

export async function getTasks(patientId: string, date: string) {
  const tasks = await api<ServerTask[]>(`${base(patientId)}/tasks?date=${date}`)
  return tasks.map(
    (task): Task => ({ ...task, date, status: statusOf({ ...task, date }) }),
  )
}

export const getExtraRecords = (patientId: string, date: string) =>
  api<ExtraRecord[]>(`${base(patientId)}/records?date=${date}&scope=extra`)

// O reenvio repete também as horas: o servidor compara o conteúdo.
export const saveRecord = (patientId: string, draft: RecordDraft) =>
  withIntent(`record:${draft.id}:${draft.at}`, (_, createdAt) =>
    api<CareRecord>(`${base(patientId)}/records`, {
      method: 'POST',
      body: { ...draft, createdAt },
      deviceTime: true,
    }),
  )

export const updateRecord = (
  { patientId, id, version }: CareRecord,
  draft: RecordDraft,
) =>
  api<CareRecord>(`${base(patientId)}/records/${id}`, {
    method: 'PUT',
    body: { ...draft, version, createdAt: new Date().toISOString() },
  })

export const undoRecord = (patientId: string, recordId: string) =>
  api(`${base(patientId)}/records/${recordId}/undo`, {
    method: 'POST',
    body: { createdAt: new Date().toISOString() },
  })

export const getVitalsRanges = (patientId: string) =>
  api<Record<string, VitalsRange>>(`${base(patientId)}/vitals-ranges`)
