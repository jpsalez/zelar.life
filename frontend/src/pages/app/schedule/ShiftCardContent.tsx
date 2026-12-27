import type { Caregiver, Gap, Shift } from '../../../api/schedule.ts'
import ShiftDetail from './ShiftDetail.tsx'
import WhoCovers from './WhoCovers.tsx'

type CardTarget =
  { kind: 'who'; session: number; gap: Gap } | { kind: 'shift'; shift: Shift }

type ShiftCardContentProps = {
  target: CardTarget
  caregivers: Caregiver[]
  shifts: Shift[]
  userId: string
  busy: boolean
  onChoose: (gap: Gap, caregiver: Caregiver) => void
  onAdjust: (gap: Gap, caregiverId: string) => void
  onSlot: (slot: Gap) => void
  // Só o responsável, e só em turno que ainda não terminou.
  onEdit?: (shift: Shift) => void
  onCancel?: (shift: Shift) => void
  // Só quem foi escalado.
  onConfirm?: (shift: Shift) => void
  onDecline?: (shift: Shift) => void
}

// O miolo do cartão aberto ao lado de um bloco: "Quem fica?" ou o turno.
export default function ShiftCardContent({
  target,
  caregivers,
  shifts,
  userId,
  busy,
  onChoose,
  onAdjust,
  onSlot,
  onEdit,
  onCancel,
  onConfirm,
  onDecline,
}: ShiftCardContentProps) {
  if (target.kind === 'who') {
    const { gap } = target
    return (
      <WhoCovers
        // Outro horário começa sem a pessoa escolhida no anterior.
        key={target.session}
        slot={gap}
        caregivers={caregivers}
        shifts={shifts}
        userId={userId}
        busy={busy}
        onChoose={(caregiver) => onChoose(gap, caregiver)}
        onAdjust={(caregiverId) => onAdjust(gap, caregiverId)}
        onSlot={onSlot}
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
