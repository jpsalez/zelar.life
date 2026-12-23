import type { ReactNode } from 'react'
import DayNavigator from './DayNavigator.tsx'
import { formatLongDay } from '../../../utils/date.ts'
import styles from './DayHeader.module.css'
import { useDay } from './useDay.ts'

type DayHeaderProps = {
  title: string
  summary?: ReactNode
  progress?: number // de 0 a 1
}

// Cabeçalho fixo das telas do dia: título, o dia
// com os botões de navegar e, opcionalmente, um resumo e a barra de progresso.
export default function DayHeader({
  title,
  summary,
  progress,
}: DayHeaderProps) {
  const { today, date, setDate } = useDay()

  return (
    <header className={styles.head}>
      <h1 className={styles.title}>{title}</h1>
      <div className={styles.line}>
        <p className={styles.date} aria-live="polite">
          {formatLongDay(date)}
          {date !== today && (
            <button
              type="button"
              className={styles.back}
              onClick={() => setDate(today)}
            >
              Voltar para hoje
            </button>
          )}
        </p>
        {summary && <p className={styles.summary}>{summary}</p>}
        <DayNavigator date={date} onChange={setDate} />
      </div>
      {progress !== undefined && (
        <div className={styles.progress} aria-hidden>
          <span style={{ width: `${progress * 100}%` }} />
        </div>
      )}
    </header>
  )
}
