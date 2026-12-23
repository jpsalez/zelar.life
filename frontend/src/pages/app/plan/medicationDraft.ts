import type {
  Condition,
  Days,
  MedicationForm,
  MedicationInput,
  MedicationRoute,
  Schedule,
} from '../../../api/plan.ts'
import { toMinutes, todayISO } from '../../../utils/date.ts'
import { validateDays } from './daysDraft.ts'

const MIN_DOSE_GAP_MINUTES = 60

// O que o formulário guarda. Os dados de cada modo de "Quando" ficam todos aqui,
// para não se perderem se a pessoa trocar de modo e voltar.
export type MedicationDraft = {
  name: string
  strength: string
  form: MedicationForm
  amount: string
  route: MedicationRoute
  kind: Schedule['kind']
  times: string[]
  everyHours: number
  startsAt: string
  reason: string
  minIntervalHours: number
  maxPerDay: string
  days: Days
  condition: Condition
  durationKind: 'continuous' | 'period'
  until: string
  lateToleranceMinutes: number
  prescribedBy: string
  notes: string
}

export function toDraft(medication?: MedicationInput): MedicationDraft {
  const schedule = medication?.schedule
  return {
    name: medication?.name ?? '',
    strength: medication?.strength ?? '',
    form: medication?.form ?? 'tablet',
    amount: String(medication?.amount ?? 1),
    route: medication?.route ?? 'oral',
    kind: schedule?.kind ?? 'fixed',
    times: schedule?.kind === 'fixed' ? schedule.times : ['08:00'],
    everyHours: schedule?.kind === 'interval' ? schedule.everyHours : 8,
    startsAt: schedule?.kind === 'interval' ? schedule.startsAt : '06:00',
    reason: schedule?.kind === 'as_needed' ? schedule.reason : '',
    minIntervalHours:
      schedule?.kind === 'as_needed' ? schedule.minIntervalHours : 6,
    maxPerDay: String(schedule?.kind === 'as_needed' ? schedule.maxPerDay : 4),
    days: medication?.days ?? { kind: 'every_day' },
    condition: medication?.condition ?? 'none',
    durationKind: medication?.duration.kind ?? 'continuous',
    until:
      medication?.duration.kind === 'period'
        ? medication.duration.until
        : todayISO(),
    lateToleranceMinutes: medication?.lateToleranceMinutes ?? 60,
    prescribedBy: medication?.prescribedBy ?? '',
    notes: medication?.notes ?? '',
  }
}

function scheduleOf(draft: MedicationDraft): Schedule {
  switch (draft.kind) {
    case 'fixed':
      return { kind: 'fixed', times: draft.times.toSorted() }
    case 'interval':
      return {
        kind: 'interval',
        everyHours: draft.everyHours,
        startsAt: draft.startsAt,
      }
    case 'as_needed':
      return {
        kind: 'as_needed',
        reason: draft.reason.trim(),
        minIntervalHours: draft.minIntervalHours,
        maxPerDay: Number(draft.maxPerDay),
      }
  }
}

export const toInput = (
  draft: MedicationDraft,
  id?: string,
): MedicationInput => ({
  id,
  name: draft.name.trim(),
  strength: draft.strength.trim(),
  form: draft.form,
  amount: Number(draft.amount.replace(',', '.')),
  route: draft.route,
  schedule: scheduleOf(draft),
  days: draft.days,
  condition: draft.condition,
  duration:
    draft.durationKind === 'continuous'
      ? { kind: 'continuous' }
      : { kind: 'period', until: draft.until },
  lateToleranceMinutes: draft.lateToleranceMinutes,
  prescribedBy: draft.prescribedBy.trim() || undefined,
  notes: draft.notes.trim() || undefined,
})

// Os dois horários mais próximos, se estiverem a menos de 1 hora um do outro.
export function closestDoses(times: string[]) {
  const sorted = times.toSorted()
  for (let index = 1; index < sorted.length; index++) {
    const gap = toMinutes(sorted[index]) - toMinutes(sorted[index - 1])
    if (gap < MIN_DOSE_GAP_MINUTES) return [sorted[index - 1], sorted[index]]
  }
  return null
}

// A primeira coisa que falta, ou null se dá para salvar.
export function validateMedication(draft: MedicationDraft) {
  if (!draft.name.trim()) return 'Escreva o nome do remédio.'
  if (!(Number(draft.amount.replace(',', '.')) > 0)) {
    return 'Informe a quantidade por dose.'
  }
  if (draft.kind === 'fixed' && draft.times.length === 0) {
    return 'Adicione ao menos um horário.'
  }
  if (draft.kind === 'as_needed' && !draft.reason.trim()) {
    return 'Escreva para que serve a dose.'
  }
  if (draft.kind === 'as_needed' && !(Number(draft.maxPerDay) >= 1)) {
    return 'Informe o máximo de doses por dia.'
  }
  return draft.kind === 'as_needed' ? null : validateDays(draft.days)
}
