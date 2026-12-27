import { Check } from 'lucide-react'
import { useState } from 'react'
import type { Task } from '../../../api/records.ts'
import { useExpire } from '../../../hooks/useExpire.ts'
import { clockNow } from '../../../utils/date.ts'
import styles from './NowCard.module.css'

type DoneCardProps = {
  tasks: Task[]
  nextTime?: string
  onUndo: () => void
  onExpire: () => void
}

// O cartão "Agora" logo depois do "Fiz": confirma ali mesmo e dá para desfazer.
export default function DoneCard({
  tasks,
  nextTime,
  onUndo,
  onExpire,
}: DoneCardProps) {
  const [doneAt] = useState(clockNow)
  useExpire(onExpire)

  return (
    <section className={styles.card} role="status">
      <p className={`${styles.when} ${styles.doneAt}`}>Feito às {doneAt}</p>
      <ul className={styles.list}>
        {tasks.map(({ id, title }) => (
          <li key={id}>
            {title}
            <span className={styles.mark}>
              <Check size={16} strokeWidth={2.6} aria-hidden />
            </span>
          </li>
        ))}
      </ul>
      <div className={styles.foot}>
        <p>{nextTime ? `Próxima às ${nextTime}` : 'Tudo feito por hoje'}</p>
        <button
          type="button"
          className={`button ${styles.skip}`}
          onClick={onUndo}
        >
          Desfazer
        </button>
      </div>
    </section>
  )
}
