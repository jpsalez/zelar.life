import { TriangleAlert } from 'lucide-react'
import styles from './InlineNotice.module.css'

// Aviso curto em cinza, para o que não impede de seguir (vermelho é só emergência).
export default function InlineNotice({ message }: { message: string }) {
  if (!message) return null

  return (
    <p role="status" className={styles.notice}>
      <TriangleAlert aria-hidden size={18} className={styles.icon} />
      {message}
    </p>
  )
}
