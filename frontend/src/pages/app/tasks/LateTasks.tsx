import { TriangleAlert } from 'lucide-react'
import { useState } from 'react'
import type { Task } from '../../../api/records.ts'
import Sheet from '../../../components/Sheet.tsx'
import styles from './Tasks.module.css'

type LateTasksProps = {
  tasks: Task[]
  onDone: (task: Task) => void
  onSkip: (task: Task) => void
}

// As atrasadas numa linha só; "Resolver" abre uma por uma.
export default function LateTasks({ tasks, onDone, onSkip }: LateTasksProps) {
  const [open, setOpen] = useState(false)
  const title = `${tasks.length} ${tasks.length === 1 ? 'atrasada' : 'atrasadas'}`

  // Uma folha de cada vez: esta fecha antes de a do registro abrir.
  const leaveTo = (action: (task: Task) => void, task: Task) => {
    setOpen(false)
    action(task)
  }

  return (
    <>
      <div className={styles.late}>
        <TriangleAlert size={18} aria-hidden />
        <p>{title}</p>
        <button
          type="button"
          className="text-action"
          onClick={() => setOpen(true)}
        >
          Resolver
        </button>
      </div>
      <Sheet
        open={open}
        size="dialog"
        title={title}
        onClose={() => setOpen(false)}
      >
        <ul className={styles.list}>
          {tasks.map((task) => (
            <li key={task.id} className={styles.lateTask}>
              <p>
                {task.title}
                <small>Era para {task.time}</small>
              </p>
              <button
                type="button"
                className="button button-done"
                onClick={() => leaveTo(onDone, task)}
              >
                Fiz
              </button>
              <button
                type="button"
                className="button button-secondary"
                onClick={() => leaveTo(onSkip, task)}
              >
                Não fiz
              </button>
            </li>
          ))}
        </ul>
      </Sheet>
    </>
  )
}
