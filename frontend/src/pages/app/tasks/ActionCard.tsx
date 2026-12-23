import { TriangleAlert } from 'lucide-react'
import styles from './ActionCard.module.css'

type ActionCardProps = {
  title: string
  detail: string
  warning?: string | null
  action: string
  disabled: boolean
  onAction: () => void
}

// Cartão cinza abaixo da régua: o que se registra quando é preciso ("Se
// necessário") ou fora da lista.
export default function ActionCard({
  title,
  detail,
  warning,
  action,
  disabled,
  onAction,
}: ActionCardProps) {
  return (
    <div className={styles.card}>
      <div className={styles.text}>
        <p className={styles.title}>{title}</p>
        <p className={styles.detail}>{detail}</p>
        {warning && (
          <p className={styles.warning}>
            <TriangleAlert size={16} aria-hidden />
            {warning}
          </p>
        )}
      </div>
      <button
        type="button"
        className={
          warning
            ? `link ${styles.late}`
            : `button button-secondary ${styles.action}`
        }
        disabled={disabled}
        onClick={onAction}
      >
        {action}
      </button>
    </div>
  )
}
