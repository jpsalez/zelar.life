import { Pencil } from 'lucide-react'
import type { Shift } from '../../../api/schedule.ts'
import styles from './CardContent.module.css'
import { periodLabel, repeatLabel } from './dates.ts'
import { STATUS_ICONS, STATUS_LABELS } from './status.ts'

type ShiftDetailProps = {
  shift: Shift
  // Só o responsável, e só em turno que ainda não terminou.
  onEdit?: () => void
  onCancel?: () => void
}

// O miolo do cartão do turno (o título é o nome de quem cuida).
export default function ShiftDetail({
  shift,
  onEdit,
  onCancel,
}: ShiftDetailProps) {
  const StatusIcon = STATUS_ICONS[shift.status]

  return (
    <>
      <p className={styles.subtitle}>{periodLabel(shift)}</p>
      <p className={styles.status}>
        <StatusIcon size={16} aria-hidden />
        {STATUS_LABELS[shift.status]}
      </p>
      {shift.repeat.kind !== 'none' && (
        <p className={styles.subtitle}>Repete: {repeatLabel(shift.repeat)}</p>
      )}
      {onEdit && (
        <ul className={styles.actions}>
          <li>
            <button type="button" onClick={onEdit}>
              <Pencil size={22} aria-hidden />
              Editar
            </button>
          </li>
        </ul>
      )}
      {onCancel && (
        <button type="button" className={styles.link} onClick={onCancel}>
          Cancelar turno
        </button>
      )}
    </>
  )
}
