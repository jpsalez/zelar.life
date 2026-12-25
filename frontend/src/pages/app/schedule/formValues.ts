import type { Repeat, Shift, ShiftInput } from '../../../api/schedule.ts'
import {
  addDays,
  atClock,
  formatClock,
  toISODate,
} from '../../../utils/date.ts'

export type RepeatKind = Repeat['kind']

export type FormValues = {
  caregiverId: string
  date: string
  start: string
  end: string
  repeat: RepeatKind
  weekdays: number[]
  every: number
  rotation: { hoursOn: number; hoursOff: number }
  until: string // "" = nunca
}

export function valuesFromRange(
  start: Date,
  end: Date,
  caregiverId: string,
): FormValues {
  return {
    caregiverId,
    date: toISODate(start),
    start: formatClock(start),
    end: formatClock(end),
    repeat: 'none',
    weekdays: [],
    every: 2,
    rotation: { hoursOn: 12, hoursOff: 36 },
    until: '',
  }
}

export function blankValues(date: string, caregiverId: string) {
  return valuesFromRange(
    atClock('08:00', date),
    atClock('18:00', date),
    caregiverId,
  )
}

export function valuesFromShift({
  start,
  end,
  caregiver,
  repeat,
  until,
}: Shift) {
  return {
    ...valuesFromRange(new Date(start), new Date(end), caregiver.id),
    repeat: repeat.kind,
    weekdays: repeat.kind === 'weekdays' ? repeat.days : [],
    every: repeat.kind === 'every_n_days' ? repeat.every : 2,
    ...(repeat.kind === 'rotation' && {
      rotation: { hoursOn: repeat.hoursOn, hoursOff: repeat.hoursOff },
    }),
    until: until ?? '',
  }
}

// Dias da semana sem nenhum dia marcado não repete em dia nenhum.
export const isComplete = ({ repeat, weekdays }: FormValues) =>
  repeat !== 'weekdays' || weekdays.length > 0

// Fim igual ou antes do início: o turno termina no dia seguinte.
export function endsNextDay({ start, end }: FormValues) {
  return end <= start
}

export function rangeOf(values: FormValues) {
  const endDay = endsNextDay(values) ? addDays(values.date, 1) : values.date
  const start = atClock(values.start, values.date)
  const end = atClock(values.end, endDay)
  return { start, end }
}

function repeatOf({ repeat, weekdays, every, rotation }: FormValues): Repeat {
  switch (repeat) {
    case 'weekdays':
      return { kind: 'weekdays', days: weekdays }
    case 'rotation':
      return { kind: 'rotation', ...rotation }
    case 'every_n_days':
      return { kind: 'every_n_days', every }
    default:
      return { kind: repeat }
  }
}

export function toInput(values: FormValues): ShiftInput {
  const { start, end } = rangeOf(values)
  return {
    caregiverId: values.caregiverId,
    start: start.toISOString(),
    end: end.toISOString(),
    repeat: repeatOf(values),
    until: values.until || null,
  }
}
