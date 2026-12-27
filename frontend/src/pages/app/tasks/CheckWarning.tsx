import { TriangleAlert } from 'lucide-react'
import styles from './TaskRow.module.css'

export default function CheckWarning({ text }: { text: string }) {
  return (
    <small className={styles.warning}>
      <TriangleAlert size={14} aria-hidden />
      {text}
    </small>
  )
}
