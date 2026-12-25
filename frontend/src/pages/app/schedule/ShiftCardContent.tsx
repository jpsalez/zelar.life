import type { Caregiver, Gap, Shift } from '../../../api/schedule.ts'
import ShiftDetail from './ShiftDetail.tsx'
import WhoCovers from './WhoCovers.tsx'

export type CardTarget =
  { kind: 'who'; gap: Gap } | { kind: 'shift'; shift: Shift }

type ShiftCardContentProps = {
  target: CardTarget
  caregivers: Caregiver[]
  busy: boolean
  onChoose: (gap: Gap, caregiver: Caregiver) => void
  onAdjust: (gap: Gap) => void
  // Só o responsável, e só em turno que ainda não terminou.
  onEdit?: (shift: Shift) => void
  onCancel?: (shift: Shift) => void
  // Só quem foi escalado.
  onConfirm?: (shift: Shift) => void
  onDecline?: (shift: Shift) => void
}

// O miolo do cartão aberto ao lado de um bloco: "Quem cobre?" ou o turno.
export default function ShiftCardContent({
  target,
  caregivers,
  busy,
  onChoose,
  onAdjust,
  onEdit,
  onCancel,
  onConfirm,
  onDecline,
}: ShiftCardContentProps) {
  if (target.kind === 'who') {
    const { gap } = target
    return (
      <WhoCovers
        caregivers={caregivers}
        busy={busy}
        onChoose={(caregiver) => onChoose(gap, caregiver)}
        onAdjust={() => onAdjust(gap)}
      />
    )
  }
  const { shift } = target
  return (
    <ShiftDetail
      shift={shift}
      onEdit={onEdit && (() => onEdit(shift))}
      onCancel={onCancel && (() => onCancel(shift))}
      onConfirm={onConfirm && (() => onConfirm(shift))}
      onDecline={onDecline && (() => onDecline(shift))}
    />
  )
}
