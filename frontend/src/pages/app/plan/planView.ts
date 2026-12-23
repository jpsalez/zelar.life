import type {
  Medication,
  MedicationInput,
  PlanItemRef,
  Routine,
  RoutineInput,
} from '../../../api/plan.ts'
import type { EffectiveChoice } from '../../../utils/date.ts'

// O que o painel (gaveta, diálogo ou folha) mostra agora.
export type View =
  | { kind: 'detail'; item: Medication | Routine }
  | {
      kind: 'medication'
      medication?: Medication
      // Receitas lidas na foto, de uma em uma.
      prescription?: { items: MedicationInput[]; index: number }
    }
  | { kind: 'routine'; routine?: Routine }
  | { kind: 'suspend' | 'delete'; item: Medication | Routine }
  | { kind: 'reading' }
  | { kind: 'unreadable' }

export type PlanHandlers = {
  onView: (view: View) => void
  onClose: () => void
  onSaveMedication: (
    input: MedicationInput,
    effective: EffectiveChoice,
  ) => Promise<void>
  onSaveRoutine: (
    input: RoutineInput,
    effective: EffectiveChoice,
  ) => Promise<void>
  onSuspend: (
    ref: PlanItemRef,
    reason: string,
    effective: EffectiveChoice,
  ) => Promise<void>
  onDelete: (ref: PlanItemRef) => Promise<void>
  onReactivate: (ref: PlanItemRef) => Promise<void>
  onPhoto: (photo: File) => void
}
