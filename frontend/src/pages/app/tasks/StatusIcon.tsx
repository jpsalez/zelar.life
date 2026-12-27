import { Check, Clock, Minus } from 'lucide-react'
import { isSkipped, type Task } from '../../../api/records.ts'
import styles from './Tasks.module.css'

// Feita, não feita ou ainda à espera de envio.
export default function StatusIcon({ record }: Pick<Task, 'record'>) {
  if (record && isSkipped(record)) return <Minus size={20} aria-hidden />
  // O relógio é o registro que ainda espera envio.
  if (record?.unsent) return <Clock size={20} aria-hidden />
  return <Check size={20} className={styles.done} aria-hidden />
}
