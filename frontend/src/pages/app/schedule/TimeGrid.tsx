import { type CSSProperties, useEffect, useRef, useState } from 'react'
import type { Gap, Schedule } from '../../../api/schedule.ts'
import { minutesOfDay, parseISODate } from '../../../utils/date.ts'
import DayColumn, { type OnSlot } from './DayColumn.tsx'
import { dayLabel, dayNumber, WEEKDAYS } from './dates.ts'
import type { BlockActions } from './ShiftBlock.tsx'
import styles from './TimeGrid.module.css'

type TimeGridProps = BlockActions & {
  days: string[] // um dia ou a semana
  today: string
  schedule: Schedule
  draft?: Gap // o turno que está sendo agendado
  onSlot?: OnSlot // só o responsável agenda
  onPast?: () => void
}

const HOURS = Array.from({ length: 24 }, (_, hour) => hour)
const MORNING = 7

// A hora de agora, em minutos desde 00:00, atualizada a cada minuto.
function useNowMinutes() {
  const minutes = () => minutesOfDay(new Date())
  const [now, setNow] = useState(minutes)
  useEffect(() => {
    const timer = setInterval(() => setNow(minutes()), 60_000)
    return () => clearInterval(timer)
  }, [])
  return now
}

// A grade de horas, com rolagem própria: uma coluna por dia.
export default function TimeGrid({
  days,
  today,
  schedule,
  ...columnProps
}: TimeGridProps) {
  const now = useNowMinutes()
  const scroller = useRef<HTMLDivElement>(null)
  const firstHour = useRef<HTMLLIElement>(null)
  const [openingHour] = useState(() =>
    days.includes(today) ? Math.max(0, Math.floor(now / 60) - 1) : MORNING,
  )

  // Abre perto de agora, e não na madrugada.
  useEffect(() => {
    if (!scroller.current || !firstHour.current) return
    scroller.current.scrollTop = firstHour.current.offsetTop
  }, [])

  return (
    <div
      ref={scroller}
      className={styles.scroller}
      style={{ '--days': days.length } as CSSProperties}
    >
      {days.length > 1 && (
        <div className={styles.head}>
          <span />
          {days.map((day) => (
            <span
              key={day}
              className={styles.dayHead}
              aria-current={day === today ? 'date' : undefined}
            >
              {WEEKDAYS[parseISODate(day).getDay()]}
              <strong>{dayNumber(day)}</strong>
            </span>
          ))}
        </div>
      )}
      <div className={styles.body}>
        <ol className={styles.hours} aria-hidden>
          {HOURS.map((hour) => (
            <li
              key={hour}
              ref={hour === openingHour ? firstHour : undefined}
              style={{ '--from': hour * 60 } as CSSProperties}
            >
              {hour > 0 && `${String(hour).padStart(2, '0')}:00`}
            </li>
          ))}
        </ol>
        {days.map((day) => (
          <DayColumn
            key={day}
            day={day}
            label={dayLabel(day)}
            now={day === today ? now : undefined}
            isPast={day < today}
            schedule={schedule}
            {...columnProps}
          />
        ))}
      </div>
    </div>
  )
}
