import type {
  CareNote,
  CareNoteInput,
  CarePlan,
  Medication,
  MedicationInput,
  PlanItemRef,
  PrescriptionItem,
  Routine,
  RoutineInput,
} from '../../../api/plan.ts'
import type { EffectiveChoice } from '../../../utils/date.ts'

// O que o painel (gaveta, diálogo ou folha) mostra agora.
export type View = { notice?: string } & ViewKind

type ViewKind =
  | { kind: 'detail'; item: Medication | Routine }
  | {
      kind: 'medication'
      medication?: Medication
      // Receitas lidas na foto, de uma em uma.
      prescription?: { items: PrescriptionItem[]; index: number }
    }
  | { kind: 'routine'; routine?: Routine }
  | { kind: 'care-note'; note?: CareNote }
  | { kind: 'suspend' | 'delete'; item: Medication | Routine }
  | { kind: 'reading' }
  | { kind: 'unreadable'; message?: string }

export type PlanHandlers = {
  onView: (view: View) => void
  onClose: () => void
  onSaveMedication: (
    input: MedicationInput,
    effective: EffectiveChoice,
    confirmAllergy: boolean,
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
  onSaveNote: (input: CareNoteInput, note?: CareNote) => Promise<void>
  onDeleteNote: (note: CareNote) => Promise<void>
}

const clock = ({ timing }: Routine) =>
  timing.kind === 'fixed' ? timing.time : timing.from

export const byClock = (a: Routine, b: Routine) =>
  clock(a).localeCompare(clock(b))

// A mesma vista com o item como está gravado agora; `null` quando ele saiu do
// plano.
export function refreshView(
  view: View,
  { medications, routines, notes }: CarePlan,
) {
  const items = [...medications, ...routines]
  const find = <Item extends Medication | Routine>(item: Item) =>
    items.find(({ id }) => id === item.id) as Item | undefined
  if ('item' in view) {
    const item = find(view.item)
    return item ? { ...view, item } : null
  }
  if (view.kind === 'medication' && view.medication) {
    const medication = find(view.medication)
    return medication ? { ...view, medication } : null
  }
  if (view.kind === 'routine' && view.routine) {
    const routine = find(view.routine)
    return routine ? { ...view, routine } : null
  }
  if (view.kind === 'care-note' && view.note) {
    const note = notes.find(({ id }) => id === view.note?.id)
    return note ? { ...view, note } : null
  }
  return view
}
