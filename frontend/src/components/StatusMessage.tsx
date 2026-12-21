import { CircleAlert } from 'lucide-react'
import styles from './StatusMessage.module.css'

type StatusMessageProps = {
  kind: 'loading' | 'empty' | 'error'
  message: string
  onRetry?: () => void
}

// Carregando, vazio e erro num formato só: uma frase e, no erro, a nova tentativa.
export default function StatusMessage({
  kind,
  message,
  onRetry,
}: StatusMessageProps) {
  return (
    <div
      className={styles.message}
      role={kind === 'error' ? 'alert' : 'status'}
    >
      {kind === 'error' && (
        <CircleAlert aria-hidden size={22} className={styles.icon} />
      )}
      <p>{message}</p>
      {kind === 'error' && onRetry && (
        <button
          type="button"
          className="button button-secondary"
          onClick={onRetry}
        >
          Tentar de novo
        </button>
      )}
    </div>
  )
}
