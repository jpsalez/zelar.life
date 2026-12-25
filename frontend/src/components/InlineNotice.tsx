import { Check, TriangleAlert } from 'lucide-react'
import styles from './InlineNotice.module.css'

type InlineNoticeProps = {
  message: string
  done?: boolean // confirma o que foi feito, em vez de avisar
}

// Aviso curto em cinza, para o que não impede de seguir (vermelho é só emergência).
export default function InlineNotice({ message, done }: InlineNoticeProps) {
  if (!message) return null
  const Icon = done ? Check : TriangleAlert

  return (
    <p role="status" className={styles.notice}>
      <Icon aria-hidden size={18} className={styles.icon} />
      {message}
    </p>
  )
}
