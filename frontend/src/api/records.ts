// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.
import { firstName, getCurrentUser } from './auth.ts'
import {
  seedRecord,
  TEMPLATES,
  type Template,
  VITALS_RANGES,
} from './recordsSeed.ts'
import { parseISODate, toMinutes, todayISO } from '../utils/date.ts'

export type RecordType =
  | 'medication'
  | 'meal'
  | 'bath'
  | 'vitals'
  | 'exercise'
  | 'sleep'
  | 'incident'
  | 'mood'
  | 'visit'

export type TaskStatus = 'pending' | 'late' | 'done' | 'doneLate' | 'skipped'

export type MedicationData = {
  type: 'medication'
  outcome: 'given' | 'notGiven' | 'refused'
  dose: string
  reason?: 'vomited' | 'asleep' | 'ranOut' | 'other'
  reasonText?: string
}
export type MealData = {
  type: 'meal'
  food: string
  accepted: 'all' | 'threeQuarters' | 'half' | 'quarter' | 'refused'
  fluidsMl: number
}
export type BathData = {
  type: 'bath'
  kind: 'shower' | 'bed' | 'seat'
  outcome: 'done' | 'refused'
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
  outcome: 'done' | 'refused'
  minutes?: number
  reaction?: string
}
export type SleepData = { type: 'sleep'; hours: number; wakeUps: number }
export type IncidentData = {
  type: 'incident'
  description: string
  severity: 'mild' | 'moderate' | 'severe'
  actionTaken?: string
}
export type MoodData = {
  type: 'mood'
  mood: 'cheerful' | 'normal' | 'down' | 'confused' | 'agitated'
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

export type CareRecord = {
  id: string
  patientId: string
  taskId?: string
  at: string // ISO: hora em que aconteceu
  recordedLate: boolean // "registrado depois"
  by: { name: string; via: 'form' | 'assistant' }
  data: RecordData
  edits: { name: string; at: string; before: RecordData }[]
}

export type Task = {
  id: string
  kind: 'medication' | 'routine' | 'asNeeded'
  recordType: RecordType
  title: string // "Losartana 50 mg"
  time: string // "HH:mm", ou início da janela
  status: TaskStatus
  record?: CareRecord
  asNeeded?: { takenToday: number; maxPerDay: number; availableFrom?: string }
}

export type RecordDraft = Pick<CareRecord, 'taskId' | 'at' | 'data'>

export type VitalsRange = {
  normal: [number, number]
  critical: [number, number]
}

const LATE_AFTER_MS = 2 * 60_000 // depois disso o registro é "registrado depois"
const TOLERANCE = 30 // minutos de "Agora" depois da hora marcada
const records = new Map<string, CareRecord>()
const seededDays = new Set<string>()

const networkDelay = (ms = 300) =>
  new Promise((resolve) => setTimeout(resolve, ms))
const author = () => {
  const user = getCurrentUser()
  return user ? firstName(user) : 'Você'
}
const minutesOf = (moment: Date) => moment.getHours() * 60 + moment.getMinutes()
const endOf = (template: Template) =>
  toMinutes(template.time) + (template.windowMinutes ?? 0)

// Passado: tudo feito. Hoje: o que já passou do prazo vem feito, menos o item
// mais recente, que fica atrasado.
function seedDay(patientId: string, date: string, now: number) {
  const key = `${patientId}:${date}`
  if (seededDays.has(key)) return
  seededDays.add(key)

  const today = todayISO()
  if (date > today) return
  const closed = (TEMPLATES[patientId] ?? []).filter(
    (template) =>
      !template.asNeeded &&
      (date < today || endOf(template) + TOLERANCE <= now),
  )
  const seeded = date === today ? closed.slice(0, -1) : closed
  seeded.forEach((template, index) => {
    const record = seedRecord(
      patientId,
      `${key}:${template.key}`,
      template,
      index,
      parseISODate(date),
    )
    records.set(record.id, record)
  })
}

function statusOf(
  record: CareRecord | undefined,
  date: string,
  now: number,
  template: Template,
) {
  if (record) {
    const { data } = record
    const skipped =
      (data.type === 'medication' && data.outcome !== 'given') ||
      (data.type === 'meal' && data.accepted === 'refused') ||
      ((data.type === 'bath' || data.type === 'exercise') &&
        data.outcome === 'refused')
    if (skipped) return 'skipped'
    const late = minutesOf(new Date(record.at)) > endOf(template) + TOLERANCE
    return late ? 'doneLate' : 'done'
  }
  const today = todayISO()
  if (date > today) return 'pending'
  if (date < today || now >= endOf(template) + TOLERANCE) return 'late'
  return 'pending'
}

function toTask(
  patientId: string,
  date: string,
  now: number,
  template: Template,
): Task {
  const id = `${patientId}:${date}:${template.key}`
  const matching = [...records.values()].filter(({ taskId }) => taskId === id)
  const base = {
    id,
    kind: template.kind,
    recordType: template.recordType,
    title: template.title,
    time: template.time,
  }

  if (template.asNeeded) {
    const { takenBefore, maxPerDay, availableFrom } = template.asNeeded
    return {
      ...base,
      status: 'pending',
      asNeeded: {
        takenToday: takenBefore + matching.length,
        maxPerDay,
        availableFrom,
      },
    }
  }
  const record = matching.at(-1)
  return {
    ...base,
    status: statusOf(record, date, now, template),
    record,
  }
}

export async function getTasks(
  patientId: string,
  date: string,
): Promise<Task[]> {
  await networkDelay()
  const now = minutesOf(new Date())
  seedDay(patientId, date, now)
  return (TEMPLATES[patientId] ?? [])
    .map((template) => toTask(patientId, date, now, template))
    .sort((a, b) => toMinutes(a.time) - toMinutes(b.time))
}

export async function saveRecord(
  patientId: string,
  draft: RecordDraft,
): Promise<CareRecord> {
  await networkDelay()
  const saved: CareRecord = {
    id: crypto.randomUUID(),
    patientId,
    ...draft,
    recordedLate: Date.now() - new Date(draft.at).getTime() > LATE_AFTER_MS,
    by: { name: author(), via: 'form' },
    edits: [],
  }
  records.set(saved.id, saved)
  return saved
}

export async function updateRecord(
  recordId: string,
  data: RecordData,
  at: string,
): Promise<CareRecord> {
  await networkDelay()
  const record = records.get(recordId)
  if (!record) throw new Error('Registro não encontrado.')
  const updated: CareRecord = {
    ...record,
    data,
    at,
    edits: [
      ...record.edits,
      { name: author(), at: new Date().toISOString(), before: record.data },
    ],
  }
  records.set(recordId, updated)
  return updated
}

export async function undoRecord(recordId: string): Promise<void> {
  await networkDelay()
  records.delete(recordId)
}

export async function getVitalsRanges(
  _patientId: string,
): Promise<Record<string, VitalsRange>> {
  return VITALS_RANGES
}
