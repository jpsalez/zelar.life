import type { Medication, Routine } from '../../../api/plan.ts'
import {
  CONDITION_LABELS,
  daysText,
  formatDate,
  hoursText,
  joinList,
  lowerFirst,
  VITAL_LABELS,
} from '../../../utils/planText.ts'

// A linha de apoio de cada item da lista: horários e orientação.

const sentence = (parts: (string | false | undefined)[]) =>
  parts.filter(Boolean).join(', ')

export function medicationRow({
  schedule,
  days,
  condition,
  duration,
}: Medication) {
  if (schedule.kind === 'as_needed') {
    return `Se necessário: ${lowerFirst(schedule.reason.trim())}`
  }
  return sentence([
    schedule.kind === 'fixed'
      ? joinList(schedule.times.toSorted())
      : `A cada ${hoursText(schedule.everyHours)}`,
    condition !== 'none' && CONDITION_LABELS[condition].toLowerCase(),
    days.kind !== 'every_day' && daysText(days),
    duration.kind === 'period' && `até ${formatDate(duration.until)}`,
  ])
}

export function routineRow({
  timing,
  recurrence,
  vitals,
  instructions,
}: Routine) {
  return sentence([
    timing.kind === 'fixed'
      ? timing.time
      : `Entre ${timing.from} e ${timing.to}`,
    recurrence.kind !== 'every_day' && daysText(recurrence),
    vitals
      ? `medir ${joinList(vitals.measure.map((kind) => VITAL_LABELS[kind].toLowerCase()))}`
      : instructions,
  ])
}
