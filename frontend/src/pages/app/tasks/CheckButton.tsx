import { Check } from 'lucide-react'
import type { Task } from '../../../api/records.ts'
import styles from './CheckButton.module.css'

type CheckButtonProps = {
  task: Task
  disabled: boolean
  onCheck: () => void
}

// O círculo que registra com um toque.
export default function CheckButton({
  task,
  disabled,
  onCheck,
}: CheckButtonProps) {
  return (
    <button
      type="button"
      className={styles.check}
      disabled={disabled}
      aria-label={`Registrar ${task.title}`}
      onClick={onCheck}
    >
      <span>
        <Check size={18} aria-hidden />
      </span>
    </button>
  )
}
