import { Play } from 'lucide-react'
import { useState } from 'react'
import styles from './AppLayout.module.css'

// O turno ainda é local; a passagem de turno (6.6) entra quando aquela tela
// existir.
export default function ShiftControl() {
  const [startedAt, setStartedAt] = useState<string | null>(null)

  if (!startedAt) {
    return (
      <button
        type="button"
        className={`button ${styles.startShift}`}
        onClick={() =>
          setStartedAt(
            new Date().toLocaleTimeString('pt-BR', {
              hour: '2-digit',
              minute: '2-digit',
            }),
          )
        }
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
        <strong>desde {startedAt}</strong>
      </p>
      <button
        type="button"
        className={`button button-secondary ${styles.startShift}`}
        onClick={() => setStartedAt(null)}
      >
        Encerrar turno
      </button>
    </div>
  )
}
