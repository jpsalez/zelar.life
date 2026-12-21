import { Check, TriangleAlert } from 'lucide-react'
import type { Task } from '../../../api/records.ts'
import { doneText } from './recordData.ts'
import styles from './TaskRow.module.css'

type TaskRowProps = {
  task: Task
  canRecord: boolean
  onCheck: () => void
  onOpen: () => void
}

// Círculo | hora | nome. Tocar na linha abre os detalhes. A segunda linha, sob
// o nome, diz o que foi feito ou que está atrasada.
export default function TaskRow({
  task,
  canRecord,
  onCheck,
  onOpen,
}: TaskRowProps) {
  const { record, asNeeded } = task
  const detail = asNeeded
    ? `${asNeeded.takenToday} de ${asNeeded.maxPerDay} hoje · a partir de ${asNeeded.availableFrom}`
    : doneText(task)

  return (
    <li className={styles.row}>
      {record ? (
        <span className={styles.done} aria-hidden>
          <Check size={16} strokeWidth={3} />
        </span>
      ) : (
        <button
          type="button"
          className={styles.check}
          disabled={!canRecord}
          aria-label={`Marcar ${task.title} como feito`}
          onClick={onCheck}
        />
      )}
      <button
        type="button"
        className={styles.info}
        disabled={!canRecord && !record}
        onClick={onOpen}
      >
        <span className={styles.time}>{asNeeded ? '' : task.time}</span>
        <span className={styles.text}>
          <strong className={styles.title}>{task.title}</strong>
          {task.status === 'late' && (
            <span className={styles.late}>
              <TriangleAlert size={16} aria-hidden />
              Atrasado
            </span>
          )}
          {detail && <span className={styles.detail}>{detail}</span>}
        </span>
      </button>
    </li>
  )
}
