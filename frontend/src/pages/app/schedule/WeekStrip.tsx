import type { Gap } from '../../../api/schedule.ts'
import { parseISODate } from '../../../utils/date.ts'
import { dayLabel, dayNumber, gapsOnDay, WEEKDAYS } from './dates.ts'
import styles from './WeekStrip.module.css'

type WeekStripProps = {
  days: string[]
  today: string
  selected: string
  gaps: Gap[]
  onSelect: (day: string) => void
}

// Celular: os 7 dias da semana; o escolhido fica em azul e o que tem horário
// vago ganha um ponto (e a frase no `aria-label`).
export default function WeekStrip({
  days,
  today,
  selected,
  gaps,
  onSelect,
}: WeekStripProps) {
  return (
    <ul className={styles.strip}>
      {days.map((day) => {
        const vacancies = gapsOnDay(day, gaps).length
        return (
          <li key={day}>
            <button
              type="button"
              className={styles.day}
              aria-pressed={day === selected}
              aria-current={day === today ? 'date' : undefined}
              aria-label={`${dayLabel(day)}${vacancies ? `, ${vacancies} sem ninguém` : ''}`}
              onClick={() => onSelect(day)}
            >
              <span className={styles.weekday} aria-hidden>
                {WEEKDAYS[parseISODate(day).getDay()][0]}
              </span>
              <span className={styles.number} aria-hidden>
                {dayNumber(day)}
              </span>
              <span
                className={styles.dot}
                data-vacant={vacancies > 0}
                aria-hidden
              />
            </button>
          </li>
        )
      })}
    </ul>
  )
}
