import type {
  Condition,
  Days,
  Limits,
  Medication,
  MedicationForm,
  MedicationInput,
  MedicationRoute,
  Routine,
  RoutineInput,
  RoutineType,
  VitalKind,
} from '../api/plan.ts'
import { parseISODate, toISODate } from './date.ts'

// Rótulos e frases do Plano de cuidados, usados nas telas e no Histórico.

export const FORM_LABELS: Record<MedicationForm, string> = {
  tablet: 'Comprimido',
  capsule: 'Cápsula',
  drops: 'Gotas',
  ml: 'ml',
  sachet: 'Sachê',
  patch: 'Adesivo',
  ointment: 'Pomada',
}

const FORM_UNITS: Record<MedicationForm, [string, string]> = {
  tablet: ['comprimido', 'comprimidos'],
  capsule: ['cápsula', 'cápsulas'],
  drops: ['gota', 'gotas'],
  ml: ['ml', 'ml'],
  sachet: ['sachê', 'sachês'],
  patch: ['adesivo', 'adesivos'],
  ointment: ['aplicação', 'aplicações'],
}

export const ROUTE_LABELS: Record<MedicationRoute, string> = {
  oral: 'Oral',
  topical: 'Tópica',
  inhaled: 'Inalatória',
  sublingual: 'Sublingual',
  injectable: 'Injetável',
}

export const CONDITION_LABELS: Record<Condition, string> = {
  none: 'Tanto faz',
  fasting: 'Em jejum',
  before_meal: 'Antes da refeição',
  after_meal: 'Após a refeição',
}

export const ROUTINE_TYPE_LABELS: Record<RoutineType, string> = {
  meal: 'Refeição',
  bath: 'Banho',
  hygiene: 'Higiene',
  vitals: 'Sinais vitais',
  exercise: 'Exercício',
  hydration: 'Água',
  repositioning: 'Posição',
  diaper: 'Fralda',
  walk: 'Caminhada',
  other: 'Outro',
}

export const ROUTINE_GROUPS: Record<RoutineType, string> = {
  meal: 'Refeições',
  hydration: 'Refeições',
  vitals: 'Saúde',
  bath: 'Banho e movimento',
  hygiene: 'Banho e movimento',
  diaper: 'Banho e movimento',
  exercise: 'Banho e movimento',
  repositioning: 'Banho e movimento',
  walk: 'Banho e movimento',
  other: 'Outras',
}

export const VITAL_LABELS: Record<VitalKind, string> = {
  pressure: 'Pressão',
  glucose: 'Glicemia',
  saturation: 'Saturação',
  temperature: 'Temperatura',
  weight: 'Peso',
}

const WEEKDAYS = [
  'domingos',
  'segundas',
  'terças',
  'quartas',
  'quintas',
  'sextas',
  'sábados',
]

export const WEEKDAY_SHORT = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']

const LIMIT_UNITS: Record<VitalKind, string> = {
  pressure: '',
  glucose: '',
  saturation: '%',
  temperature: ' °C',
  weight: ' kg',
}

// "Glicemia abaixo de 54 ou acima de 300"
export function limitsText(kind: VitalKind, { min, max, diastolic }: Limits) {
  const unit = LIMIT_UNITS[kind]
  const parts =
    kind === 'pressure'
      ? [
          max !== undefined &&
            diastolic !== undefined &&
            `a partir de ${max} por ${diastolic}`,
        ]
      : [
          min !== undefined && `abaixo de ${min}${unit}`,
          max !== undefined && `acima de ${max}${unit}`,
        ]
  return `${VITAL_LABELS[kind]} ${parts.filter(Boolean).join(' ou ') || 'sem limite definido'}`
}

const capitalize = (text: string) =>
  text.charAt(0).toUpperCase() + text.slice(1)
const lowerFirst = (text: string) =>
  text.charAt(0).toLowerCase() + text.slice(1)

export function joinList(items: string[]) {
  if (items.length < 2) return items.join('')
  return `${items.slice(0, -1).join(', ')} e ${items.at(-1)}`
}

export const formatDate = (iso: string) =>
  parseISODate(
    iso.includes('T') ? toISODate(new Date(iso)) : iso,
  ).toLocaleDateString('pt-BR')

export const hoursText = (hours: number) =>
  `${hours} ${hours === 1 ? 'hora' : 'horas'}`

export function daysText(days: Days) {
  switch (days.kind) {
    case 'every_day':
      return 'todos os dias'
    case 'weekdays':
      return `às ${joinList(days.days.toSorted().map((day) => WEEKDAYS[day]))}`
    case 'every_n_days':
      return `a cada ${days.every} dias`
  }
}

function daysShort(days: Days) {
  if (days.kind === 'every_day') return 'todo dia'
  if (days.kind === 'every_n_days') return daysText(days)
  return joinList(days.days.toSorted().map((day) => WEEKDAYS[day].slice(0, 3)))
}

const sortedTimes = (times: string[]) => times.toSorted()

// "1 comprimido"
const quantityText = ({ amount, form }: MedicationInput) =>
  `${amount} ${FORM_UNITS[form][amount > 1 ? 1 : 0]}`

function dose(medication: MedicationInput) {
  const { schedule } = medication
  const quantity = quantityText(medication)
  switch (schedule.kind) {
    case 'fixed':
      return `${quantity} às ${joinList(sortedTimes(schedule.times))}`
    case 'interval':
      return `${quantity} a cada ${hoursText(schedule.everyHours)}, a partir das ${schedule.startsAt}`
    case 'as_needed':
      return `${quantity} se ${lowerFirst(schedule.reason.trim())}, no mínimo ${hoursText(schedule.minIntervalHours)} entre doses, até ${schedule.maxPerDay} por dia`
  }
}

const CONDITION_PHRASES: Record<Condition, string> = {
  none: '',
  fasting: 'em jejum',
  before_meal: 'antes da refeição',
  after_meal: 'após a refeição',
}

// A dose e os dias: o que a prévia e o detalhe têm em comum.
const doseAndDays = (medication: MedicationInput) =>
  [
    dose(medication),
    medication.schedule.kind === 'as_needed' ? '' : daysText(medication.days),
  ].filter(Boolean)

// A prévia do formulário e do Histórico: "1 comprimido às 08:00 e 20:00, todos
// os dias, após a refeição".
export const describeMedication = (medication: MedicationInput) =>
  [...doseAndDays(medication), CONDITION_PHRASES[medication.condition]]
    .filter(Boolean)
    .join(', ')

export const describeMedicationDetail = (medication: MedicationInput) =>
  `${[
    ...doseAndDays(medication),
    `por via ${lowerFirst(ROUTE_LABELS[medication.route])}`,
  ].join(', ')}.`

// As duas linhas de apoio da lista, abaixo do nome.
export function medicationRowLines(medication: Medication) {
  const { schedule, days, condition, duration } = medication
  if (schedule.kind === 'as_needed') {
    return [
      `Se ${lowerFirst(schedule.reason.trim())}`,
      `Mínimo ${schedule.minIntervalHours} h entre doses · até ${schedule.maxPerDay} por dia`,
    ]
  }
  const when =
    schedule.kind === 'fixed'
      ? joinList(sortedTimes(schedule.times))
      : `a cada ${hoursText(schedule.everyHours)}`
  const rest = [
    condition === 'none' ? '' : CONDITION_LABELS[condition],
    daysShort(days),
    duration.kind === 'period'
      ? `até ${formatDate(duration.until)}`
      : condition === 'none'
        ? 'contínuo'
        : '',
  ].filter(Boolean)
  return [`${quantityText(medication)} · ${when}`, capitalize(rest.join(' · '))]
}

export function describeRoutine({
  name,
  timing,
  recurrence,
  vitals,
}: RoutineInput) {
  const when =
    timing.kind === 'fixed'
      ? ` às ${timing.time}, ${daysText(recurrence)}`
      : `, ${daysText(recurrence)}, entre ${timing.from} e ${timing.to}`
  return `${name}${when}${vitals ? '. Avisa a família se passar dos limites.' : ''}`
}

export function routineRowLines(routine: Routine) {
  const { timing, recurrence, vitals, instructions } = routine
  const when =
    timing.kind === 'fixed'
      ? timing.time
      : `Entre ${timing.from} e ${timing.to}`
  const extra = vitals
    ? `${capitalize(joinList(vitals.measure.map((kind) => VITAL_LABELS[kind].toLowerCase())))} · avisa se passar dos limites`
    : instructions
  return [`${when} · ${daysText(recurrence)}`, extra].filter(
    (line): line is string => Boolean(line),
  )
}
