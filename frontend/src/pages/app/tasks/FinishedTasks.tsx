import { ChevronDown } from 'lucide-react'
import type { Task } from '../../../api/records.ts'
import { checkWarning, doneText } from '../records/recordData.ts'
import StatusIcon from './StatusIcon.tsx'
import styles from './Tasks.module.css'
import TaskRow from './TaskRow.tsx'

type FinishedTasksProps = { tasks: Task[]; onOpen: (task: Task) => void }

// O que já foi respondido hoje, recolhido.
export default function FinishedTasks({ tasks, onOpen }: FinishedTasksProps) {
  const skipped = tasks.filter(({ status }) => status === 'skipped').length
  const done = tasks.length - skipped
  const summary = [
    done > 0 && `${done} ${done === 1 ? 'feita' : 'feitas'}`,
    skipped > 0 && `${skipped} não ${skipped === 1 ? 'feita' : 'feitas'}`,
  ]

  return (
    // O que precisa ser conferido não fica recolhido.
    <details className={styles.finished} open={tasks.some(checkWarning)}>
      <summary>
        {summary.filter(Boolean).join(', ')}
        <ChevronDown size={18} aria-hidden />
      </summary>
      <ul className={styles.list}>
        {tasks.map((task) => (
          <TaskRow
            key={task.id}
            time={task.time ?? ''}
            title={task.title}
            detail={doneText(task)}
            warning={checkWarning(task)}
            onOpen={() => onOpen(task)}
            trailing={<StatusIcon record={task.record} />}
          />
        ))}
      </ul>
    </details>
  )
}
