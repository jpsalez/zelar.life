import { CircleAlert } from 'lucide-react'
import styles from './FormError.module.css'

export default function FormError({ message }: { message: string }) {
  if (!message) return null

  return (
    <p role="alert" className={styles.error}>
      <CircleAlert aria-hidden size={22} className={styles.icon} />
      {message}
    </p>
  )
}
