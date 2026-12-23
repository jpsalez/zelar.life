import type { Task } from '../../../api/records.ts'
import { openTasks } from '../records/recordData.ts'
import styles from './NextTask.module.css'

type NextTaskProps = {
  tasks: Task[] | null
  locked: boolean
  onDone: (task: Task) => void
  onSkip: (task: Task) => void
}

// A próxima tarefa de hoje e os botões "Fiz" e "Não fiz". No celular é a barra preta
// fixa embaixo; no computador, o cartão do painel.
export default function NextTask({
  tasks,
  locked,
  onDone,
  onSkip,
}: NextTaskProps) {
  if (!tasks) return null
  const next = openTasks(tasks)[0]

  if (!next) {
    return (
      <section className={styles.next} data-next-task>
        <p className={styles.empty}>Tudo feito por hoje.</p>
      </section>
    )
  }

  const late = next.status === 'late'

  return (
    <section className={styles.next} data-next-task>
      <div className={styles.text}>
        <p className={`label ${styles.label} ${late ? styles.late : ''}`}>
          {late ? 'Próxima · atrasada' : 'Próxima tarefa'}
        </p>
        <p className={styles.title}>{next.title}</p>
        <p className={`${styles.time} ${late ? styles.late : ''}`}>
          {[next.time, late && 'Atrasada'].filter(Boolean).join(' · ')}
        </p>
      </div>
      <div className={styles.actions}>
        <button
          type="button"
          className="button button-done"
          disabled={locked}
          onClick={() => onDone(next)}
        >
          Fiz
        </button>
        <button
          type="button"
          className={`button ${styles.skip}`}
          disabled={locked}
          onClick={() => onSkip(next)}
        >
          Não fiz
        </button>
      </div>
    </section>
  )
}
