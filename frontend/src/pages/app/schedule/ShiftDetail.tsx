import type { Shift } from '../../../api/schedule.ts'
import styles from './CardContent.module.css'
import { periodLabel, repeatLabel } from './dates.ts'
import { STATUS_ICONS, STATUS_LABELS } from './status.ts'

type ShiftDetailProps = {
  shift: Shift
  // Só o responsável, e só em turno que ainda não terminou.
  onEdit?: () => void
  onCancel?: () => void
  // Só quem foi escalado.
  onConfirm?: () => void
  onDecline?: () => void
}

// O miolo do cartão do turno (o título é o nome de quem cuida).
export default function ShiftDetail({
  shift,
  onEdit,
  onCancel,
  onConfirm,
  onDecline,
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
      {onConfirm && (
        <button
          type="button"
          className={`button ${styles.primary}`}
          onClick={onConfirm}
        >
          Confirmar
        </button>
      )}
      <div className={styles.actions}>
        {onDecline && (
          <button
            type="button"
            className="button button-secondary"
            onClick={onDecline}
          >
            Não posso
          </button>
        )}
        {onCancel && (
          <button
            type="button"
            className="button button-secondary"
            onClick={onCancel}
          >
            Cancelar turno
          </button>
        )}
        {onEdit && (
          <button
            type="button"
            className="button button-secondary"
            onClick={onEdit}
          >
            Editar
          </button>
        )}
      </div>
    </>
  )
}
