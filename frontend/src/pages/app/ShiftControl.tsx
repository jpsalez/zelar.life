import { Play } from 'lucide-react'
import styles from './ShiftControl.module.css'

type ShiftControlProps = {
  started: boolean
  elsewhere: string | null // nome do paciente do turno em andamento
  onClick: () => void
  className?: string
}

// O turno ainda é local, até o back-end existir.
export default function ShiftControl({
  started,
  elsewhere,
  onClick,
  className = '',
}: ShiftControlProps) {
  if (elsewhere) {
    return (
      <p className={`${styles.elsewhere} ${className}`}>
        Em turno com {elsewhere}
      </p>
    )
  }
  if (!started) {
    return (
      <button
        type="button"
        className={`button ${className}`}
        aria-label="Iniciar turno"
        onClick={onClick}
      >
        <Play size={16} aria-hidden />
        <span data-label>Iniciar turno</span>
      </button>
    )
  }

  return (
    <button
      type="button"
      className={`button button-secondary ${className}`}
      onClick={onClick}
    >
      Encerrar turno
    </button>
  )
}
