import { Check, Clock, Minus } from 'lucide-react'
import { isSkipped, type Task } from '../../../api/records.ts'
import styles from './TaskAction.module.css'

type TaskActionProps = { task: Task; canRecord: boolean; onCheck: () => void }

// À direita da linha: o círculo que registra com um toque ou, se já foi
// registrada, o sinal de feito (ou o traço neutro de "não feita"). O relógio é
// o registro que ainda espera envio.
export default function TaskAction({
  task,
  canRecord,
  onCheck,
}: TaskActionProps) {
  if (task.record && isSkipped(task.record)) {
    return (
      <span className={styles.skipped} aria-hidden>
        <Minus size={20} />
      </span>
    )
  }
  if (task.record) {
    return (
      <span className={styles.done} aria-hidden>
        {task.record.unsent ? <Clock size={22} /> : <Check size={24} />}
      </span>
    )
  }

  return (
    <button
      type="button"
      className={styles.check}
      disabled={!canRecord}
      aria-label={`Registrar ${task.title}`}
      onClick={onCheck}
    >
      <Check size={24} aria-hidden />
    </button>
  )
}
