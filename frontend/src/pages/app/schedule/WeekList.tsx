import type { Schedule } from '../../../api/schedule.ts'
import { formatLongDay, parseISODate } from '../../../utils/date.ts'
import DayTimeline from './DayTimeline.tsx'
import { dayNumber, shortMonth, WEEKDAYS } from './dates.ts'
import type { BlockActions } from './ShiftBlock.tsx'
import styles from './WeekList.module.css'

type WeekListProps = BlockActions & {
  days: string[]
  today: string
  schedule: Schedule
  onOpenDay: (day: string) => void
}

// Celular: os sete dias, um embaixo do outro, com o dia à esquerda.
export default function WeekList({
  days,
  today,
  schedule,
  onOpenDay,
  ...actions
}: WeekListProps) {
  return (
    <div>
      {days.map((day, index) => (
        <section
          key={day}
          className={styles.day}
          aria-label={formatLongDay(day)}
        >
          <h2 className={styles.title}>
            <button type="button" onClick={() => onOpenDay(day)}>
              {day === today ? 'Hoje' : WEEKDAYS[parseISODate(day).getDay()]}
              <span className={styles.date}>
                {dayNumber(day)} {shortMonth(day)}
              </span>
            </button>
          </h2>
          <DayTimeline
            day={day}
            schedule={schedule}
            withContinued={index === 0}
            {...actions}
          />
        </section>
      ))}
    </div>
  )
}
