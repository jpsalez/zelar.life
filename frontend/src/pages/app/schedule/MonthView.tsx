import type { Gap, Schedule, Shift } from '../../../api/schedule.ts'
import { formatLongDay, isPast, toISODate } from '../../../utils/date.ts'
import { dayLabel, dayNumber, gapsOnDay, isShift, rangeLabel } from './dates.ts'
import styles from './MonthView.module.css'

const MAX_PILLS = 2
const WEEKDAY_HEADS = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb']

type MonthViewProps = {
  days: string[]
  month: string // "2026-12"
  today: string
  // Só no celular: tocar no dia mostra a lista dele embaixo. No computador, o
  // número abre a visão Dia.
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
  // Escolhido em azul; hoje, quando não é o escolhido, com contorno.
  const emphasis = (day: string) => {
    if (day === (selected ?? today)) return 'ink'
    return day === today ? 'today' : undefined
  }

  return (
    <div data-compact={selected !== undefined}>
      <ul className={styles.heads} aria-hidden>
        {WEEKDAY_HEADS.map((name) => (
          <li key={name}>{selected ? name[0] : name}</li>
        ))}
      </ul>
      <ul className={styles.grid}>
        {days.map((day) => {
          const gaps = gapsOnDay(day, schedule.gaps)
          const shifts = schedule.shifts.filter(
            ({ start }) => toISODate(new Date(start)) === day,
          )
          // O vago que já passou não pede nada: só faria volume.
          const upcoming = gaps.filter((gap) => !isPast(gap.end))
          const vacant = selected ? gaps : upcoming
          const pills = [...shifts, ...upcoming].sort((a, b) =>
            a.start.localeCompare(b.start),
          )

          return (
            <li
              key={day}
              className={styles.cell}
              data-outside={!day.startsWith(month)}
            >
              <button
                type="button"
                className={styles.number}
                data-emphasis={emphasis(day)}
                aria-pressed={selected ? day === selected : undefined}
                aria-label={`${formatLongDay(day)}${vacant.length ? `, ${vacant.length} sem ninguém` : ''}`}
                onClick={() => onSelect(day)}
              >
                {dayNumber(day)}
              </button>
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
                          {item.caregiver.name} {rangeLabel(item)}
                        </button>
                      ) : (
                        <button
                          type="button"
                          className={`${styles.pill} ${styles.gap}`}
                          aria-label={`Sem ninguém, ${dayLabel(day)}, ${rangeLabel(item)}`}
                          disabled={!onGap}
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
