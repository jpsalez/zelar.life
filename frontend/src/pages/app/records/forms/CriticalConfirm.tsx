import styles from './CriticalConfirm.module.css'

type CriticalConfirmProps = {
  message: string
  alarms: boolean // salvar chama a família
  pending: boolean
  onFix: () => void
}

// Os botões ficam dentro do formulário: "Está certo" envia, "Corrigir" volta.
export default function CriticalConfirm({
  message,
  alarms,
  pending,
  onFix,
}: CriticalConfirmProps) {
  return (
    <div className={styles.confirm} role="alert">
      <p>
        {message}. Está certo?{alarms && ' A família será avisada.'}
      </p>
      <div className={styles.actions}>
        <button type="submit" className="button" disabled={pending}>
          Está certo
        </button>
        <button
          type="button"
          className="button button-secondary"
          onClick={onFix}
        >
          Corrigir
        </button>
      </div>
    </div>
  )
}
