import { TriangleAlert } from 'lucide-react'
import type { Task } from '../../../api/records.ts'
import styles from './TaskDetail.module.css'

type TaskDetailProps = {
  task: Task
  onDone: () => void
  onSkip: () => void
}

// O detalhe de uma tarefa ainda aberta, com as duas ações.
export default function TaskDetail({ task, onDone, onSkip }: TaskDetailProps) {
  return (
    <div className={styles.detail}>
      <div>
        {task.time && <p className={styles.time}>Previsto {task.time}</p>}
        {task.status === 'late' && (
          <p className={styles.late}>
            <TriangleAlert aria-hidden size={18} />
            Atrasada
          </p>
        )}
      </div>
      <div className={styles.actions}>
        <button type="button" className="button button-done" onClick={onDone}>
          Fiz
        </button>
        <button
          type="button"
          className="button button-secondary"
          onClick={onSkip}
        >
          Não fiz
        </button>
      </div>
    </div>
  )
}
