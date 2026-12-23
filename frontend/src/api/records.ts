// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.
import { firstName, getCurrentUser } from './auth.ts'
import { getPatients } from './care.ts'
import {
  seedRecord,
  TEMPLATES,
  type Template,
  VITALS_RANGES,
} from './recordsSeed.ts'
import {
  atClock,
  fromMinutes,
  parseISODate,
  toMinutes,
  toISODate,
  todayISO,
} from '../utils/date.ts'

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
  skipped?: { reason: string } // "Não fiz": texto livre; as frases prontas só o preenchem
  note?: string // observação opcional, em qualquer registro
  by: { name: string; via: 'form' | 'assistant' }
  offShift?: boolean // "fora do turno"
  overLimit?: { reason: string } // "se necessário" fora do intervalo ou do máximo
  byFamily?: boolean // "registrado por familiar"
  data: RecordData
  edits: { name: string; at: string; before: RecordData }[]
}

export type Task = {
  id: string
  kind: 'medication' | 'routine' | 'asNeeded'
  recordType: RecordType
  title: string // "Losartana 50 mg"
  time: string // "HH:mm", ou início da janela
  windowEnd?: string // fim da janela (banho 09:00–10:00)
  status: TaskStatus
  record?: CareRecord
  asNeeded?: AsNeededState
}

export type AsNeededState = {
  takenInDay: number // nas últimas 24 h corridas
  maxPerDay: number
  minIntervalHours: number
  availableAt?: string // ISO: fim do intervalo mínimo
}

// Um registro do dia fora da régua: "se necessário" ou "Outro registro".
export type ExtraRecord = { record: CareRecord; taskTitle?: string }

export type RecordDraft = Pick<
  CareRecord,
  'taskId' | 'at' | 'data' | 'skipped' | 'note' | 'overLimit'
>

export type VitalsRange = {
  normal: [number, number]
  critical: [number, number]
}

const HOUR_MS = 60 * 60_000
const DAY_MS = 24 * HOUR_MS
const LATE_AFTER_MS = 2 * 60_000 // depois disso o registro é "registrado depois"
export const TOLERANCE_MINUTES = 30 // depois disso a tarefa fica atrasada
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
      (date < today || endOf(template) + TOLERANCE_MINUTES <= now),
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
    if (record.skipped) return 'skipped'
    const late =
      minutesOf(new Date(record.at)) > endOf(template) + TOLERANCE_MINUTES
    return late ? 'doneLate' : 'done'
  }
  const today = todayISO()
  if (date > today) return 'pending'
  if (date < today || now >= endOf(template) + TOLERANCE_MINUTES) return 'late'
  return 'pending'
}

const taskId = (patientId: string, date: string, key: string) =>
  `${patientId}:${date}:${key}`

// Doses das últimas 24 h (mesmo as de ontem) e o fim do intervalo mínimo.
function asNeededState(
  patientId: string,
  date: string,
  { key, asNeeded }: Template & Required<Pick<Template, 'asNeeded'>>,
): AsNeededState {
  const given = [...records.values()]
    .filter(
      (record) =>
        record.patientId === patientId &&
        record.taskId?.endsWith(`:${key}`) &&
        Date.now() - new Date(record.at).getTime() < DAY_MS,
    )
    .map(({ at }) => new Date(at).getTime())
  const { takenBefore, maxPerDay, minIntervalHours, lastAt } = asNeeded
  const last = Math.max(atClock(lastAt, parseISODate(date)).getTime(), ...given)
  return {
    takenInDay: takenBefore + given.length,
    maxPerDay,
    minIntervalHours,
    availableAt: new Date(last + minIntervalHours * HOUR_MS).toISOString(),
  }
}

function toTask(
  patientId: string,
  date: string,
  now: number,
  template: Template,
): Task {
  const id = taskId(patientId, date, template.key)
  const matching = [...records.values()].filter(({ taskId }) => taskId === id)
  const base = {
    id,
    kind: template.kind,
    recordType: template.recordType,
    title: template.title,
    time: template.time,
    windowEnd: template.windowMinutes
      ? fromMinutes(endOf(template))
      : undefined,
  }

  const { asNeeded } = template
  if (asNeeded) {
    return {
      ...base,
      status: 'pending',
      asNeeded: asNeededState(patientId, date, { ...template, asNeeded }),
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

export async function getExtraRecords(
  patientId: string,
  date: string,
): Promise<ExtraRecord[]> {
  await networkDelay()
  const asNeeded = (TEMPLATES[patientId] ?? []).filter(
    (template) => template.asNeeded,
  )
  return [...records.values()]
    .filter(
      (record) =>
        record.patientId === patientId &&
        toISODate(new Date(record.at)) === date,
    )
    .flatMap((record) => {
      if (!record.taskId) return [{ record }]
      const template = asNeeded.find(({ key }) =>
        record.taskId?.endsWith(`:${key}`),
      )
      return template ? [{ record, taskTitle: template.title }] : []
    })
    .sort((a, b) => a.record.at.localeCompare(b.record.at))
}

export async function saveRecord(
  patientId: string,
  draft: RecordDraft,
  offShift: boolean, // o servidor calcula; o simulado não conhece o turno
): Promise<CareRecord> {
  await networkDelay()
  const saved: CareRecord = {
    id: crypto.randomUUID(),
    patientId,
    ...draft,
    recordedLate: Date.now() - new Date(draft.at).getTime() > LATE_AFTER_MS,
    by: { name: author(), via: 'form' },
    offShift,
    byFamily:
      getPatients().find(({ id }) => id === patientId)?.role === 'family',
    edits: [],
  }
  records.set(saved.id, saved)
  return saved
}

export async function updateRecord(
  recordId: string,
  data: RecordData,
  at: string,
  skipped?: CareRecord['skipped'],
): Promise<CareRecord> {
  await networkDelay()
  const record = records.get(recordId)
  if (!record) throw new Error('Registro não encontrado.')
  const updated: CareRecord = {
    ...record,
    data,
    at,
    skipped,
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
