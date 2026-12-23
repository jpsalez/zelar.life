import { type CSSProperties, useEffect, useState } from 'react'
import type { Gap, Schedule, Shift } from '../../../api/schedule.ts'
import { parseISODate } from '../../../utils/date.ts'
import {
  dayLabel,
  dayNumber,
  daySegments,
  gapsOnDay,
  WEEKDAYS,
} from './dates.ts'
import ShiftBlock from './ShiftBlock.tsx'
import styles from './WeekGrid.module.css'

type WeekGridProps = {
  days: string[]
  today: string
  schedule: Schedule
  onShift: (shift: Shift, anchor: HTMLElement) => void
  onGap?: (gap: Gap, anchor: HTMLElement) => void
  gapAction: string
  busy: boolean
}

const HOUR_LABELS = Array.from({ length: 12 }, (_, index) => index * 2)

// A hora de agora, em minutos desde 00:00, atualizada a cada minuto.
function useNowMinutes() {
  const minutes = () => new Date().getHours() * 60 + new Date().getMinutes()
  const [now, setNow] = useState(minutes)
  useEffect(() => {
    const timer = setInterval(() => setNow(minutes()), 60_000)
    return () => clearInterval(timer)
  }, [])
  return now
}

// Computador: a coluna de horas e os 7 dias, 24px por hora.
export default function WeekGrid({
  days,
  today,
  schedule,
  onShift,
  onGap,
  gapAction,
  busy,
}: WeekGridProps) {
  const now = useNowMinutes()

  return (
    <div className={styles.grid}>
      <div className={styles.head}>
        <span />
        {days.map((day) => {
          const vacancies = gapsOnDay(day, schedule.gaps).length
          return (
            <div key={day} className={styles.dayHead}>
              <span className={styles.weekday}>
                {WEEKDAYS[parseISODate(day).getDay()]}
              </span>
              <span className={styles.number} data-today={day === today}>
                {dayNumber(day)}
              </span>
              {vacancies > 0 && (
                <span className={styles.vacant}>
                  {vacancies} {vacancies > 1 ? 'vagos' : 'vago'}
                </span>
              )}
            </div>
          )
        })}
      </div>
      <div className={styles.body}>
        <ol className={styles.hours} aria-hidden>
          {HOUR_LABELS.map((hour) => (
            <li key={hour} style={{ '--from': hour * 60 } as CSSProperties}>
              {String(hour).padStart(2, '0')}h
            </li>
          ))}
          {days.includes(today) && (
            <li
              className={styles.nowLabel}
              style={{ '--from': now } as CSSProperties}
            >
              Agora
            </li>
          )}
        </ol>
        {days.map((day) => (
          <div
            key={day}
            className={styles.column}
            role="group"
            aria-label={dayLabel(day)}
          >
            {daySegments(day, schedule.shifts, schedule.gaps).map((segment) => (
              <div
                key={segment.key}
                className={styles.slot}
                style={
                  {
                    '--from': segment.from,
                    '--to': segment.to,
                  } as CSSProperties
                }
              >
                <ShiftBlock
                  segment={segment}
                  layout="grid"
                  onShift={onShift}
                  onGap={onGap}
                  gapAction={gapAction}
                  busy={busy}
                />
              </div>
            ))}
            {day === today && (
              <div
                className={styles.now}
                style={{ '--from': now } as CSSProperties}
                aria-hidden
              />
            )}
          </div>
        ))}
      </div>
    </div>
  )
}
