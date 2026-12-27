import { type ReactNode, useState } from 'react'
import type { RoutineInput, RoutineType } from '../../../api/plan.ts'
import Segmented from '../../../components/Segmented.tsx'
import NewTaskForm from './forms/NewTaskForm.tsx'
import styles from './forms/RecordForm.module.css'

type NewTaskProps = {
  type: RoutineType
  recordForm: ReactNode // o formulário de "Já foi feita"
  onAdd: (input: RoutineInput) => Promise<void>
  onDone: () => void
}

const WHEN = [
  { value: 'todo', label: 'Para fazer' },
  { value: 'done', label: 'Já foi feita' },
] as const

export default function NewTask({
  type,
  recordForm,
  onAdd,
  onDone,
}: NewTaskProps) {
  const [when, setWhen] = useState<(typeof WHEN)[number]['value']>('todo')

  return (
    <div className={styles.newTask}>
      <Segmented
        label="Quando"
        options={[...WHEN]}
        value={when}
        onChange={setWhen}
      />
      {when === 'todo' ? (
        <NewTaskForm type={type} onAdd={onAdd} onDone={onDone} />
      ) : (
        recordForm
      )}
    </div>
  )
}
