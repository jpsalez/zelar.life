import type {
  Condition,
  Days,
  MedicationForm,
  MedicationInput,
  MedicationRoute,
  PrescriptionItem,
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
  form: MedicationForm | '' // "" = a foto não deixou ler
  amount: string
  route: MedicationRoute | ''
  kind: Schedule['kind']
  times: string[]
  everyHours: number
  startsAt: string
  reason: string
  minIntervalHours: number
  maxPerDay: string
  days: Days | null
  condition: Condition | null
  durationKind: 'continuous' | 'period' | null
  until: string
  lateToleranceMinutes: number
  prescribedBy: string
  notes: string
}

type Source = MedicationInput | PrescriptionItem

const NEW_MEDICATION = {
  name: '',
  strength: '',
  form: 'tablet',
  amount: 1,
  route: 'oral',
  schedule: { kind: 'fixed', times: ['08:00'] },
  days: { kind: 'every_day' },
  condition: 'none',
  duration: { kind: 'continuous' },
} satisfies Source

// Sem `medication`, o formulário começa com o mais comum. Na foto da receita o
// que não deu para ler fica em branco, para a pessoa preencher.
export function toDraft(medication: Source = NEW_MEDICATION): MedicationDraft {
  const { schedule, duration } = medication
  const fixed = schedule.kind === 'fixed' ? schedule : null
  const interval = schedule.kind === 'interval' ? schedule : null
  const asNeeded = schedule.kind === 'as_needed' ? schedule : null
  return {
    name: medication.name,
    strength: medication.strength,
    form: medication.form ?? '',
    amount: medication.amount ? String(medication.amount) : '',
    route: medication.route ?? '',
    kind: schedule.kind,
    times: fixed?.times ?? ['08:00'],
    everyHours: interval?.everyHours ?? 8,
    startsAt: interval?.startsAt ?? '08:00',
    reason: asNeeded?.reason ?? '',
    minIntervalHours: asNeeded?.minIntervalHours ?? 6,
    maxPerDay: asNeeded ? String(asNeeded.maxPerDay || '') : '4',
    days: medication.days,
    condition: medication.condition,
    durationKind: duration?.kind ?? null,
    until: duration?.kind === 'period' ? duration.until : todayISO(),
    lateToleranceMinutes:
      'lateToleranceMinutes' in medication
        ? medication.lateToleranceMinutes
        : 60,
    prescribedBy: medication.prescribedBy ?? '',
    notes: medication.notes ?? '',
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

// Os campos em branco só passam daqui depois de `validateMedication`; "se
// necessário" não tem dias nem refeição.
export const toInput = (draft: MedicationDraft): MedicationInput => ({
  name: draft.name.trim(),
  strength: draft.strength.trim(),
  form: draft.form as MedicationForm,
  amount: Number(draft.amount.replace(',', '.')),
  route: draft.route as MedicationRoute,
  schedule: scheduleOf(draft),
  days: draft.days ?? { kind: 'every_day' },
  condition: draft.condition ?? 'none',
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
  if (!draft.form || !draft.route) return 'Escolha a forma e a via.'
  if (!draft.durationKind) return 'Escolha por quanto tempo.'
  if (draft.kind === 'as_needed') return null
  if (!draft.days || !draft.condition) {
    return 'Escolha os dias e a relação com a comida.'
  }
  return validateDays(draft.days)
}

export const isFilled = (draft: MedicationDraft) =>
  Boolean(draft.form && draft.route && Number(draft.amount.replace(',', '.')))
