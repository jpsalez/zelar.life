import styles from './ShiftControl.module.css'

type ShiftControlProps = {
  started: boolean
  elsewhere: string | null // nome do paciente do turno em andamento
  onClick: () => void
  className?: string
}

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

  return (
    <button
      type="button"
      className={`button button-secondary ${className}`}
      onClick={onClick}
    >
      {started ? 'Encerrar turno' : 'Iniciar turno'}
    </button>
  )
}
