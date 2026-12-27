import { formatLongDay, isPast, parseISODate } from '../../../utils/date.ts'
import type { Gap } from '../../../api/schedule.ts'
import styles from './DayStrip.module.css'
import { dayNumber, gapsOnDay, WEEKDAYS } from './dates.ts'

type DayStripProps = {
  days: string[]
  today: string
  selected: string
  gaps: Gap[]
  onSelect: (day: string) => void
}

// A semana em cima da visão Dia: tocar troca o dia; o ponto diz que falta alguém.
export default function DayStrip({
  days,
  today,
  selected,
  gaps,
  onSelect,
}: DayStripProps) {
  return (
    <ul className={styles.strip}>
      {days.map((day) => {
        const hasGap = gapsOnDay(day, gaps).some(({ end }) => !isPast(end))
        return (
          <li key={day}>
            <button
              type="button"
              className={styles.day}
              aria-current={day === today ? 'date' : undefined}
              aria-pressed={day === selected}
              aria-label={`${formatLongDay(day)}${hasGap ? ', falta alguém' : ''}`}
              onClick={() => onSelect(day)}
            >
              {WEEKDAYS[parseISODate(day).getDay()]}
              <strong>{dayNumber(day)}</strong>
              <span className={hasGap ? styles.dot : ''} aria-hidden />
            </button>
          </li>
        )
      })}
    </ul>
  )
}
