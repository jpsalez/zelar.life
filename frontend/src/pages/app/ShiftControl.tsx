import { Play } from 'lucide-react'
import styles from './AppLayout.module.css'
import type { Shift } from './useAppContext.ts'

type ShiftControlProps = {
  shift: Shift | null
  onStart: () => void
  onEnd: () => void
}

// O turno ainda é local; a passagem de turno (6.6) entra quando aquela tela
// existir.
export default function ShiftControl({
  shift,
  onStart,
  onEnd,
}: ShiftControlProps) {
  if (!shift) {
    return (
      <button
        type="button"
        className={`button ${styles.startShift}`}
        onClick={onStart}
      >
        <Play size={16} aria-hidden />
        Iniciar turno
      </button>
    )
  }

  return (
    <div className={styles.shift}>
      <p className={styles.shiftStatus}>
        <span>Em turno</span>
        <strong>desde {shift.startedAt}</strong>
      </p>
      <button
        type="button"
        className={`button button-secondary ${styles.startShift}`}
        onClick={onEnd}
      >
        Encerrar turno
      </button>
    </div>
  )
}
