import { isOnline } from '../offline/network.ts'
import { queuedItems, whenLoaded } from '../offline/outbox.ts'
import { atClock } from '../utils/date.ts'
import { NetworkError } from './errors.ts'
import { api } from './http.ts'
import { withIntent } from './intent.ts'
import {
  changeUnsent,
  dropUnsent,
  keepRecord,
  unsentExtras,
  unsentRecordOf,
  withUnsentDoses,
} from './unsentRecords.ts'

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

export type RecordFlag =
  'possibleDoubleDose' | 'planChanged' | 'overLimit' | 'checkTime'

export type RecordStatus = 'done' | 'partial' | 'notDone' | 'notObserved'

// Na tela, a situação junta o que o servidor disse com o atraso.
export type TaskStatus = 'pending' | 'late' | 'done' | 'doneLate' | 'skipped'

export type MedicationData = {
  type: 'medication'
  dose: string
  name?: string // só no remédio fora do plano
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
  reason?: string // o porquê de não ter sido feito, ou do atraso
  at: string // ISO: hora em que aconteceu
  createdAt: string
  note?: string // observação opcional, em qualquer registro
  overLimitReason?: string // "se necessário" fora do intervalo ou do máximo
  by: { name: string; via: 'form' | 'assistant' | 'system' }
  offShift: boolean // "fora do turno"
  byFamily: boolean // "registrado por familiar"
  flags?: RecordFlag[] // o que o responsável precisa conferir
  data: RecordData
  version: number
  unsent?: boolean // só neste aparelho: aguardando envio
  deletedAt?: string // só no gravado que um conflito devolve: foi desfeito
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
  otherRecords?: CareRecord[] // mais alguém registrou a mesma dose
  asNeeded?: AsNeededState
}

export type AsNeededState = {
  takenLast24h: number
  maxPerDay: number
  minIntervalHours: number
  availableFrom?: string // ISO: fim do intervalo mínimo
}

// Um registro do dia fora da régua: "se necessário" ou avulso.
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
  confirmMedication?: boolean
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

export function isBeyondTolerance(
  {
    date,
    time,
    windowEnd,
    lateToleranceMinutes,
  }: Pick<Task, 'date' | 'time' | 'windowEnd' | 'lateToleranceMinutes'>,
  at: string,
) {
  if (!time) return false
  // Instantes, e não minutos do dia: a das 23:30 pode ser dada já no outro dia.
  const limit =
    atClock(windowEnd ?? time, date).getTime() + lateToleranceMinutes * 60_000
  return Date.parse(at) >= limit + 60_000
}

export const isPastTolerance = (task: Omit<Task, 'status'>) =>
  task.record !== undefined && isBeyondTolerance(task, task.record.at)

function statusOf(task: ServerTask & Pick<Task, 'date'>): TaskStatus {
  if (task.status === 'pending') return task.late ? 'late' : 'pending'
  if (isSkipped({ status: task.status })) return 'skipped'
  return isPastTolerance(task) ? 'doneLate' : 'done'
}

// Com mais de um registro da dose, um "feito" vale mais que os outros.
function decidingFirst(task: ServerTask): ServerTask {
  if (!task.record || !task.otherRecords?.length) return task
  const records = [task.record, ...task.otherRecords]
  const record = records.find(({ status }) => status === 'done') ?? task.record
  const otherRecords = records.filter((other) => other !== record)
  return { ...task, status: record.status, record, otherRecords }
}

const base = (patientId: string) => `/patients/${patientId}`

// O que espera envio aparece como registrado, junto do que o servidor mandou.
export async function getTasks(patientId: string, date: string) {
  const tasks = await api<ServerTask[]>(`${base(patientId)}/tasks?date=${date}`)
  await whenLoaded()
  return tasks.map(decidingFirst).map((task): Task => {
    const unsent = task.record ? undefined : unsentRecordOf(patientId, task.id)
    const shown = unsent
      ? { ...task, record: unsent, status: unsent.status }
      : task
    const asNeeded =
      task.asNeeded && withUnsentDoses(patientId, task.id, task.asNeeded)
    return { ...shown, asNeeded, date, status: statusOf({ ...shown, date }) }
  })
}

export async function getExtraRecords(patientId: string, date: string) {
  const extras = await api<ExtraRecord[]>(
    `${base(patientId)}/records?date=${date}&scope=extra`,
  )
  await whenLoaded()
  // Já aceito, mas ainda na fila: a resposta do envio se perdeu.
  const known = new Set(extras.map(({ record }) => record.id))
  const unsent = unsentExtras(patientId, date).filter(
    ({ record }) => !known.has(record.id),
  )
  return [...extras, ...unsent]
}

// Sem rede, ou com a fila ainda por sair, o registro entra na fila: nada passa
// na frente do que foi feito antes. O reenvio repete também as horas: o
// servidor compara o conteúdo.
export const saveRecord = (
  patientId: string,
  draft: RecordDraft,
  title: string,
) =>
  withIntent(`record:${draft.id}:${draft.at}`, async (_, createdAt) => {
    const body = { ...draft, createdAt }
    if (!isOnline() || queuedItems().length > 0) {
      return keepRecord(patientId, body, title)
    }
    try {
      return await api<CareRecord>(`${base(patientId)}/records`, {
        method: 'POST',
        body,
        deviceTime: true,
      })
    } catch (error) {
      if (!(error instanceof NetworkError)) throw error
      return keepRecord(patientId, body, title, true)
    }
  })

export async function updateRecord(
  { patientId, id, version, unsent }: CareRecord,
  draft: RecordDraft,
) {
  if (unsent && (await changeUnsent(id, draft))) return
  await api(`${base(patientId)}/records/${id}`, {
    method: 'PUT',
    body: { ...draft, version, createdAt: new Date().toISOString() },
  })
}

export const undoOnServer = (patientId: string, recordId: string) =>
  api(`${base(patientId)}/records/${recordId}/undo`, {
    method: 'POST',
    body: { createdAt: new Date().toISOString() },
  })

export async function undoRecord(patientId: string, recordId: string) {
  if (await dropUnsent(recordId)) return
  await undoOnServer(patientId, recordId)
}

export const getRecord = (patientId: string, recordId: string) =>
  api<CareRecord>(`${base(patientId)}/records/${recordId}`)

export const getVitalsRanges = (patientId: string) =>
  api<Record<string, VitalsRange>>(`${base(patientId)}/vitals-ranges`)
