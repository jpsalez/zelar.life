import { ChevronLeft, ChevronRight } from 'lucide-react'
import { addDays, formatDay, todayISO } from '../utils/date.ts'
import styles from './DayNavigator.module.css'

type DayNavigatorProps = { date: string; onChange: (date: string) => void }

// "‹ Hoje, dom 20 dez ›", com a volta para hoje na ponta direita.
export default function DayNavigator({ date, onChange }: DayNavigatorProps) {
  const today = todayISO()
  const isToday = date === today

  return (
    <div className={styles.navigator}>
      <button
        type="button"
        className={`${styles.arrow} ${styles.first}`}
        aria-label="Dia anterior"
        onClick={() => onChange(addDays(date, -1))}
      >
        <ChevronLeft size={24} aria-hidden />
      </button>
      <p className={styles.label} aria-live="polite">
        {isToday && 'Hoje, '}
        {formatDay(date)}
      </p>
      <button
        type="button"
        className={styles.arrow}
        aria-label="Próximo dia"
        onClick={() => onChange(addDays(date, 1))}
      >
        <ChevronRight size={24} aria-hidden />
      </button>
      {!isToday && (
        <button
          type="button"
          className={styles.back}
          onClick={() => onChange(today)}
        >
          Voltar para hoje
        </button>
      )}
    </div>
  )
}
