import { ChevronDown } from 'lucide-react'
import type { Task } from '../../../api/records.ts'
import { isOpen, scheduledOf } from './recordData.ts'
import styles from './TaskList.module.css'
import TaskRow from './TaskRow.tsx'

type TaskListProps = {
  tasks: Task[]
  day: 'past' | 'today' | 'future'
  canRecord: boolean
  onOpen: (task: Task) => void
  onCheck: (task: Task) => void
}

// Só o que falta (atrasadas primeiro, depois por hora); "Se necessário" e
// "Feitas" ficam recolhidas no fim, como linhas da própria lista.
export default function TaskList({
  tasks,
  day,
  canRecord,
  onOpen,
  onCheck,
}: TaskListProps) {
  const scheduled = scheduledOf(tasks)
  const pending = scheduled.filter(isOpen)
  const late = pending.filter(({ status }) => status === 'late')
  const upcoming = pending.filter(({ status }) => status !== 'late')
  const asNeeded = tasks.filter(({ kind }) => kind === 'asNeeded')
  const done = scheduled.filter((task) => !isOpen(task))

  const renderRow = (task: Task) => (
    <TaskRow
      key={task.id}
      task={task}
      canRecord={canRecord}
      onOpen={() => onOpen(task)}
      onCheck={() => onCheck(task)}
    />
  )
  const renderSection = (title: string, list: Task[], expanded = false) =>
    list.length > 0 && (
      <details className={styles.section} open={expanded}>
        <summary className={styles.summary}>
          {title}
          <span className={styles.count}>{list.length}</span>
          <ChevronDown size={20} aria-hidden className={styles.chevron} />
        </summary>
        <ul className={styles.list}>{list.map(renderRow)}</ul>
      </details>
    )

  return (
    <div className={styles.tasks}>
      <ul className={styles.list}>
        {late.map(renderRow)}
        {upcoming.map(renderRow)}
      </ul>
      {pending.length === 0 && (
        <p className={styles.allDone}>{EMPTY_TEXT[day]}</p>
      )}
      {renderSection('Se necessário', asNeeded)}
      {renderSection('Feitas', done, day === 'past')}
    </div>
  )
}

const EMPTY_TEXT = {
  past: 'Nada ficou pendente neste dia.',
  today: 'Tudo feito por hoje.',
  future: 'Nada marcado para este dia.',
}
