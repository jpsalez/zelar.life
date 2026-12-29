import {
  type CareRecord,
  isPastTolerance,
  isSkipped,
  type RecordData,
  type Task,
  type VitalsData,
} from '../../../api/records.ts'
import {
  addDays,
  atClock,
  formatClock,
  toISODate,
  todayISO,
  toMinutes,
} from '../../../utils/date.ts'
import {
  BATH_KINDS,
  type FormType,
  MEAL_AMOUNTS,
  SEVERITIES,
  toFormType,
} from './recordLabels.ts'
import { hasVitals } from './vitals.ts'

const joinParts = (...parts: (string | undefined)[]) =>
  parts.filter(Boolean).join(' · ')

export const isOpen = ({ status }: Task) =>
  status === 'pending' || status === 'late'

export const isDone = ({ status }: Task) =>
  status === 'done' || status === 'doneLate'

export const scheduledOf = (tasks: Task[]) =>
  tasks.filter(({ kind }) => kind !== 'asNeeded')

const RECORD_WINDOW_MS = 24 * 60 * 60 * 1000

// Corrigir e apagar: o responsável, sempre; o autor, até 24 h depois de lançar.
export const canChange = (
  { unsent, by, createdAt }: CareRecord,
  userName: string,
  responsible: boolean,
) =>
  responsible ||
  unsent ||
  (by.name === userName &&
    Date.now() - Date.parse(createdAt) <= RECORD_WINDOW_MS)

export function checkWarning({ otherRecords }: Task) {
  if (!otherRecords?.length) return undefined
  const count = otherRecords.length + 1
  return `${count === 2 ? 'Dois' : count} registros: confira`
}

// Hoje, sempre; dia passado, até 24 h depois da hora prevista (o responsável,
// quando for); dia futuro, nunca.
export function canRecord(
  { date, time }: Task,
  today: string,
  responsible: boolean,
) {
  if (date >= today) return date === today
  if (responsible) return true
  return (
    time !== undefined &&
    Date.now() - atClock(time, date).getTime() <= RECORD_WINDOW_MS
  )
}

// O dia e a hora com que o formulário abre: os do registro, os previstos da
// tarefa de um dia passado ou os de agora.
export function startMoment(task?: Task, record?: CareRecord) {
  if (!record && task?.time && task.date < todayISO()) {
    return { day: task.date, time: task.time }
  }
  const at = record ? new Date(record.at) : new Date()
  return { day: toISODate(at), time: formatClock(at) }
}

const CLOCK_FORMAT = /^([01]\d|2[0-3]):[0-5]\d$/
const OVERNIGHT_MINUTES = 12 * 60

// O dia que vai ser gravado. Numa tarefa de dia passado, hora mais de 12 h antes
// da prevista é do dia seguinte: a das 23:00 dada às 00:10. Num registro que se
// corrige, o dia só muda se a hora mudar.
export function recordDay(
  time: string,
  start: ReturnType<typeof startMoment>,
  task?: Task,
  record?: CareRecord,
) {
  if (record && time === start.time) return start.day
  if (!task?.time || task.date >= todayISO() || !CLOCK_FORMAT.test(time)) {
    return start.day
  }
  const next = addDays(task.date, 1)
  // Registrado em outro dia ainda: a hora nova não o traz de volta.
  if (record && start.day !== task.date && start.day !== next) return start.day
  const overnight =
    toMinutes(task.time) - toMinutes(time) > OVERNIGHT_MINUTES &&
    atClock(time, next) <= new Date()
  return overnight ? next : task.date
}

// Por que o "se necessário" não pode ser oferecido agora, ou null se pode.
export function asNeededWarning({ asNeeded }: Task, at = new Date()) {
  if (!asNeeded) return null
  const { takenLast24h, maxPerDay, minIntervalHours, availableFrom } = asNeeded
  if (takenLast24h >= maxPerDay) {
    return `Máximo de ${maxPerDay} doses em 24 h atingido.`
  }
  if (!availableFrom) return null
  const next = new Date(availableFrom)
  const interval = minIntervalHours * 3_600_000
  // Perto da última dose, antes ou depois dela.
  if (Math.abs(at.getTime() - (next.getTime() - interval)) < interval) {
    const clock = formatClock(next)
    return `Antes do intervalo de ${minIntervalHours} h. Próxima dose a partir das ${clock}.`
  }
  return null
}

export function defaultData(type: FormType, task?: Task): RecordData {
  switch (type) {
    case 'medication':
      return task
        ? { type, dose: task.title.match(/\d.*$/)?.[0] ?? '' }
        : { type, name: '', dose: '' }
    case 'meal':
      return { type, food: '', accepted: 'all', fluidsMl: 0 }
    case 'bath':
      return { type, kind: 'shower' }
    case 'vitals':
      return { type }
    case 'exercise':
      return { type }
    case 'sleep':
      return { type, hours: 8, wakeUps: 0 }
    case 'incident':
      return { type, category: 'other', description: '', severity: 'mild' }
    default:
      return { type }
  }
}

// Tarefas que dão para registrar com um toque, sem preencher nada.
export function canQuickRecord(task: Task) {
  const type = toFormType(task.recordType)
  return (
    task.kind !== 'asNeeded' &&
    type !== undefined &&
    !['vitals', 'sleep', 'incident'].includes(type)
  )
}

// Na edição só o formato vale; em registro novo, a hora não pode ser futura.
export function clockProblem(time: string, editing: boolean, day?: string) {
  if (!CLOCK_FORMAT.test(time)) return 'Digite a hora assim: 20:45.'
  if (editing) return null
  if (atClock(time, day) > new Date())
    return 'A hora não pode ser depois de agora.'
  return null
}

export function validate(data: RecordData) {
  if (data.type === 'medication' && data.name?.trim() === '') {
    return 'Escreva o nome do remédio.'
  }
  if (data.type === 'vitals' && !hasVitals(data)) {
    return 'Preencha ao menos um valor.'
  }
  if (data.type === 'incident' && !data.description.trim()) {
    return 'Conte o que aconteceu.'
  }
  return null
}

const MOODS = {
  cheerful: 'Alegre',
  normal: 'Normal',
  down: 'Desanimado',
  confused: 'Confuso',
  agitated: 'Agitado',
}

function vitalsText(data: VitalsData) {
  const has = (value: number | undefined) => value !== undefined
  return joinParts(
    has(data.systolic) && has(data.diastolic)
      ? `Pressão ${data.systolic}/${data.diastolic}`
      : '',
    has(data.glucose) ? `Glicose ${data.glucose}` : '',
    has(data.temperature) ? `${data.temperature} °C` : '',
    has(data.saturation) ? `Saturação ${data.saturation}%` : '',
    has(data.weight) ? `${data.weight} kg` : '',
  )
}

export function describeData(data: RecordData) {
  switch (data.type) {
    case 'medication':
      return joinParts('Dada', data.dose, data.name && 'fora do plano')
    case 'meal':
      return joinParts(
        `Aceitou ${MEAL_AMOUNTS[data.accepted]}`,
        data.food,
        data.fluidsMl ? `${data.fluidsMl} ml` : '',
      )
    case 'bath':
      return joinParts(BATH_KINDS[data.kind], data.skin)
    case 'vitals':
      return vitalsText(data)
    case 'exercise':
      return joinParts(
        'Feito',
        data.minutes ? `${data.minutes} min` : '',
        data.reaction,
      )
    case 'sleep':
      return `${data.hours} h de sono · acordou ${data.wakeUps}x`
    case 'incident':
      return `${SEVERITIES[data.severity]} · ${data.description}`
    case 'mood':
      return MOODS[data.mood]
    default:
      return 'Feito'
  }
}

export const recordMarks = ({
  offShift,
  byFamily,
  flags,
  unsent,
}: CareRecord) =>
  joinParts(
    offShift ? 'fora do turno' : undefined,
    byFamily ? 'registrado por familiar' : undefined,
    flags?.includes('planChanged') ? 'para conferir: o plano mudou' : undefined,
    unsent ? 'aguardando envio' : undefined,
  )

export const skippedLabel = ({ status }: CareRecord) =>
  status === 'notObserved' ? 'Não observado' : 'Não feita'

// Duas linhas: "Feita às 12:05 · Joana" ou "Não feita · Recusou comer · Joana",
// e, se foi registrada fora do previsto, "Previsto 12:00 · registrado 14:10".
export function doneText(task: Task) {
  const { record } = task
  if (!record) return []
  const clock = formatClock(new Date(record.at))
  const summary = isSkipped(record)
    ? joinParts(
        skippedLabel(record),
        record.reason,
        record.by.name,
        recordMarks(record),
      )
    : joinParts(`Feita às ${clock}`, record.by.name, recordMarks(record))
  return isPastTolerance(task)
    ? [summary, `Previsto ${task.time} · registrado ${clock}`]
    : [summary]
}
