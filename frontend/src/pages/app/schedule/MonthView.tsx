import type { Gap, Schedule, Shift } from '../../../api/schedule.ts'
import { formatLongDay, toISODate, toMinutes } from '../../../utils/date.ts'
import {
  clock,
  compactRange,
  dayLabel,
  dayNumber,
  endClock,
  gapsOnDay,
  isPast,
  isShift,
  rangeLabel,
} from './dates.ts'
import styles from './MonthView.module.css'

const MAX_PILLS = 2
const WEEKDAY_HEADS = ['Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb', 'Dom']

type MonthViewProps = {
  days: string[]
  month: string // "2026-12"
  today: string
  // Só no celular: tocar no dia escolhe o dia, e a lista dele aparece embaixo.
  selected?: string
  schedule: Schedule
  onSelect: (day: string) => void
  onShift: (shift: Shift, anchor: HTMLElement) => void
  onGap?: (gap: Gap, anchor: HTMLElement) => void
}

export default function MonthView({
  days,
  month,
  today,
  selected,
  schedule,
  onSelect,
  onShift,
  onGap,
}: MonthViewProps) {
  // Escolhido em azul; hoje, quando não é o escolhido, em rosado.
  const emphasis = (day: string) => {
    if (day === (selected ?? today)) return 'ink'
    return day === today ? 'rose' : undefined
  }

  return (
    <div>
      <ul className={styles.heads} aria-hidden>
        {WEEKDAY_HEADS.map((name) => (
          <li key={name}>{name}</li>
        ))}
      </ul>
      <ul className={styles.grid}>
        {days.map((day) => {
          const gaps = gapsOnDay(day, schedule.gaps)
          const shifts = schedule.shifts.filter(
            ({ start }) => toISODate(new Date(start)) === day,
          )
          const pills = [...shifts, ...gaps].sort((a, b) =>
            a.start.localeCompare(b.start),
          )

          return (
            <li
              key={day}
              className={styles.cell}
              data-outside={!day.startsWith(month)}
            >
              {selected ? (
                <button
                  type="button"
                  className={styles.number}
                  data-emphasis={emphasis(day)}
                  aria-pressed={day === selected}
                  aria-label={`${formatLongDay(day)}${gaps.length ? `, ${gaps.length} sem ninguém` : ''}`}
                  onClick={() => onSelect(day)}
                >
                  {dayNumber(day)}
                </button>
              ) : (
                <span className={styles.number} data-emphasis={emphasis(day)}>
                  {dayNumber(day)}
                </span>
              )}
              {!selected && (
                <ul className={styles.pills}>
                  {pills.slice(0, MAX_PILLS).map((item) => (
                    <li key={isShift(item) ? item.id : item.start}>
                      {isShift(item) ? (
                        <button
                          type="button"
                          className={styles.pill}
                          onClick={(event) =>
                            onShift(item, event.currentTarget)
                          }
                        >
                          {item.caregiver.name}{' '}
                          {compactRange(
                            toMinutes(clock(item.start)),
                            toMinutes(endClock(item.end)),
                          )}
                        </button>
                      ) : (
                        <button
                          type="button"
                          className={`${styles.pill} ${styles.gap}`}
                          aria-label={`Sem ninguém, ${dayLabel(day)}, ${rangeLabel(item)}`}
                          disabled={!onGap || isPast(item.end)}
                          onClick={(event) =>
                            onGap?.(item, event.currentTarget)
                          }
                        >
                          Sem ninguém
                        </button>
                      )}
                    </li>
                  ))}
                  {pills.length > MAX_PILLS && (
                    <li className={styles.more}>+{pills.length - MAX_PILLS}</li>
                  )}
                </ul>
              )}
              {selected && gaps.length > 0 && (
                <span className={styles.dot} aria-hidden />
              )}
            </li>
          )
        })}
      </ul>
    </div>
  )
}
