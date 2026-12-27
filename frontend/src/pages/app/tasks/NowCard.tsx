import { Check } from 'lucide-react'
import { isSkipped, type Task } from '../../../api/records.ts'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { checkWarning, isOpen } from '../records/recordData.ts'
import CheckButton from './CheckButton.tsx'
import CheckWarning from './CheckWarning.tsx'
import styles from './NowCard.module.css'

type NowCardProps = {
  time: string
  tasks: Task[] // todas as deste horário
  locked: boolean
  onDone: (tasks: Task[]) => void
  onSkip: (tasks: Task[]) => void
}

// O que é para fazer agora: um toque registra tudo, ou item por item.
export default function NowCard({
  time,
  tasks,
  locked,
  onDone,
  onSkip,
}: NowCardProps) {
  // Uma tarefa só: no computador basta o "Fiz" de baixo.
  const isDesktop = useIsDesktop()
  const open = tasks.filter(isOpen)

  return (
    <section className={styles.card} aria-label={`Agora, ${time}`}>
      <p className={styles.when}>Agora, {time}</p>
      <ul className={styles.list}>
        {tasks.map((task) => (
          <li key={task.id}>
            {task.title}
            {checkWarning(task) && (
              <CheckWarning text={checkWarning(task) ?? ''} />
            )}
            {isOpen(task) && !isDesktop && (
              <CheckButton
                task={task}
                disabled={locked}
                onCheck={() => onDone([task])}
              />
            )}
            {isOpen(task) && isDesktop && open.length > 1 && (
              <button
                type="button"
                className={`text-action ${styles.one}`}
                aria-label={`Fiz: ${task.title}`}
                disabled={locked}
                onClick={() => onDone([task])}
              >
                Fiz
              </button>
            )}
            {!isOpen(task) && (
              <span className={styles.result}>
                {task.record && isSkipped(task.record) ? (
                  'Não feita'
                ) : (
                  <Check size={20} aria-label="Feita" />
                )}
              </span>
            )}
          </li>
        ))}
      </ul>
      <div className={styles.actions}>
        <button
          type="button"
          className="button button-done"
          disabled={locked}
          onClick={() => onDone(open)}
        >
          {open.length > 1 ? `Fiz as ${open.length}` : 'Fiz'}
        </button>
        <button
          type="button"
          className={`button ${styles.skip}`}
          disabled={locked}
          onClick={() => onSkip(open)}
        >
          Não fiz
        </button>
      </div>
    </section>
  )
}
