import type {
  Task,
  MedicationData,
  RecordData,
  VitalsData,
} from '../../../api/records.ts'
import { formatClock } from '../../../utils/date.ts'
import {
  BATH_KINDS,
  type FormType,
  MEAL_AMOUNTS,
  MEDICATION_OUTCOMES,
  MEDICATION_REASONS,
  SEVERITIES,
  toFormType,
} from './recordLabels.ts'
import { hasVitals } from './vitals.ts'

const joinParts = (...parts: (string | undefined)[]) =>
  parts.filter(Boolean).join(' · ')

export const isOpen = ({ status }: Task) =>
  status === 'pending' || status === 'late'

export const scheduledOf = (tasks: Task[]) =>
  tasks.filter(({ kind }) => kind !== 'asNeeded')

export function defaultData(type: FormType, task?: Task): RecordData {
  switch (type) {
    case 'medication':
      return {
        type,
        outcome: 'given',
        dose: task?.title.match(/\d.*$/)?.[0] ?? '',
      }
    case 'meal':
      return { type, food: '', accepted: 'all', fluidsMl: 0 }
    case 'bath':
      return { type, kind: 'shower', outcome: 'done' }
    case 'vitals':
      return { type }
    case 'exercise':
      return { type, outcome: 'done' }
    case 'sleep':
      return { type, hours: 8, wakeUps: 0 }
    case 'incident':
      return { type, description: '', severity: 'mild' }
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

export function validate(data: RecordData) {
  if (data.type === 'vitals' && !hasVitals(data)) {
    return 'Preencha ao menos um valor.'
  }
  if (data.type === 'incident' && !data.description.trim()) {
    return 'Conte o que aconteceu.'
  }
  if (data.type === 'medication' && data.outcome !== 'given' && !data.reason) {
    return 'Escolha o motivo.'
  }
  return null
}

function reasonText({ reason, reasonText }: MedicationData) {
  if (!reason) return ''
  return reason === 'other' && reasonText
    ? reasonText
    : MEDICATION_REASONS[reason]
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
      return joinParts(
        MEDICATION_OUTCOMES[data.outcome],
        data.outcome === 'given' ? data.dose : '',
        reasonText(data),
      )
    case 'meal':
      return joinParts(
        data.accepted === 'refused'
          ? 'Recusou'
          : `Aceitou ${MEAL_AMOUNTS[data.accepted]}`,
        data.food,
        data.fluidsMl ? `${data.fluidsMl} ml` : '',
      )
    case 'bath':
      return joinParts(
        data.outcome === 'refused' ? 'Recusou' : BATH_KINDS[data.kind],
        data.skin,
      )
    case 'vitals':
      return vitalsText(data)
    case 'exercise':
      return joinParts(
        data.outcome === 'refused' ? 'Recusou' : 'Feito',
        data.minutes ? `${data.minutes} min` : '',
        data.reaction,
      )
    case 'sleep':
      return `${data.hours} h de sono · acordou ${data.wakeUps}x`
    case 'incident':
      return `${SEVERITIES[data.severity]} · ${data.description}`
    case 'mood':
      return data.mood
  }
}

// "Dada 07:05 · Joana", "Feito com atraso 08:40 · Joana", "Não dada · Vomitou".
export function doneText({ status, record }: Task) {
  if (!record) return ''
  const when = `${formatClock(new Date(record.at))} · ${record.by.name}`
  const late = record.recordedLate ? ' · registrado depois' : ''
  if (status === 'skipped') return `${describeData(record.data)}${late}`
  if (status === 'doneLate') return `Feito com atraso ${when}${late}`
  const verb = record.data.type === 'medication' ? 'Dada' : 'Feito'
  return `${verb} ${when}${late}`
}
