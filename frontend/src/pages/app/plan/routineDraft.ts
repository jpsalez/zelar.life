import {
  DEFAULT_LIMITS,
  type Days,
  type Limits,
  type Routine,
  type RoutineInput,
  type RoutineType,
  type VitalKind,
} from '../../../api/plan.ts'
import { ROUTINE_TYPE_LABELS } from '../../../utils/planText.ts'
import { validateDays } from './daysDraft.ts'

export type RoutineDraft = {
  type: RoutineType
  name: string
  timingKind: 'fixed' | 'window'
  time: string
  from: string
  to: string
  recurrence: Days
  instructions: string
  lateToleranceMinutes: number
  measure: VitalKind[]
  critical: Partial<Record<VitalKind, Limits>>
}

export const defaultLimits = (kind: VitalKind): Limits =>
  DEFAULT_LIMITS[kind] ?? {}

export function toDraft(routine?: Routine): RoutineDraft {
  const { timing, vitals } = routine ?? {}
  return {
    type: routine?.type ?? 'meal',
    name: routine?.name ?? ROUTINE_TYPE_LABELS.meal,
    timingKind: timing?.kind ?? 'fixed',
    time: timing?.kind === 'fixed' ? timing.time : '08:00',
    from: timing?.kind === 'window' ? timing.from : '09:00',
    to: timing?.kind === 'window' ? timing.to : '10:00',
    recurrence: routine?.recurrence ?? { kind: 'every_day' },
    instructions: routine?.instructions ?? '',
    lateToleranceMinutes: routine?.lateToleranceMinutes ?? 30,
    measure: vitals?.measure ?? ['pressure', 'glucose'],
    critical: vitals?.critical ?? {
      pressure: defaultLimits('pressure'),
      glucose: defaultLimits('glucose'),
    },
  }
}

export function toInput(draft: RoutineDraft, id?: string): RoutineInput {
  const critical = Object.fromEntries(
    draft.measure.map((kind) => [kind, draft.critical[kind] ?? {}]),
  )
  return {
    id,
    type: draft.type,
    name: draft.name.trim(),
    timing:
      draft.timingKind === 'fixed'
        ? { kind: 'fixed', time: draft.time }
        : { kind: 'window', from: draft.from, to: draft.to },
    recurrence: draft.recurrence,
    instructions: draft.instructions.trim() || undefined,
    lateToleranceMinutes: draft.lateToleranceMinutes,
    vitals:
      draft.type === 'vitals'
        ? { measure: draft.measure, critical }
        : undefined,
  }
}

export function validateRoutine(draft: RoutineDraft) {
  if (!draft.name.trim()) return 'Escreva o nome da rotina.'
  if (draft.timingKind === 'window' && draft.from >= draft.to) {
    return 'A janela precisa terminar depois de começar.'
  }
  if (draft.type === 'vitals' && draft.measure.length === 0) {
    return 'Escolha o que medir.'
  }
  const pressure = draft.critical.pressure
  if (
    draft.type === 'vitals' &&
    draft.measure.includes('pressure') &&
    (pressure?.max === undefined || pressure.diastolic === undefined)
  ) {
    return 'Preencha os dois valores da pressão.'
  }
  return validateDays(draft.recurrence)
}
