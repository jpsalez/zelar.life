import { ChevronRight } from 'lucide-react'
import type { Task } from '../../../api/records.ts'
import Sheet from '../../../components/Sheet.tsx'
import styles from './Tasks.module.css'

type SkipPickerProps = {
  tasks: Task[] // vazio: fechado
  onPick: (task: Task) => void
  onClose: () => void
}

// "Não fiz" com mais de uma tarefa no horário: qual delas? As outras continuam
// para fazer.
export default function SkipPicker({
  tasks,
  onPick,
  onClose,
}: SkipPickerProps) {
  return (
    <Sheet
      open={tasks.length > 0}
      size="dialog"
      title="O que não foi feito?"
      onClose={onClose}
    >
      <ul className={styles.list}>
        {tasks.map((task) => (
          <li key={task.id}>
            <button
              type="button"
              className={styles.pick}
              onClick={() => {
                onClose()
                onPick(task)
              }}
            >
              {task.title}
              <ChevronRight size={18} aria-hidden />
            </button>
          </li>
        ))}
      </ul>
    </Sheet>
  )
}
