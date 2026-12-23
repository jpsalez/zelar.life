import type { Gap, Schedule, Shift } from '../../../api/schedule.ts'
import { formatLongDay } from '../../../utils/date.ts'
import styles from './DayTimeline.module.css'
import { daySegments, segmentStart } from './dates.ts'
import ShiftBlock from './ShiftBlock.tsx'

type DayTimelineProps = {
  day: string
  schedule: Schedule
  onShift: (shift: Shift, anchor: HTMLElement) => void
  onGap?: (gap: Gap, anchor: HTMLElement) => void
  gapAction: string
  busy: boolean
}

// Celular: os turnos e os vagos do dia, com a hora de início à esquerda.
export default function DayTimeline({
  day,
  schedule,
  onShift,
  onGap,
  gapAction,
  busy,
}: DayTimelineProps) {
  return (
    <section>
      <h2 className={styles.title}>{formatLongDay(day)}</h2>
      <ol className={styles.list}>
        {daySegments(day, schedule.shifts, schedule.gaps).map((segment) => (
          <li key={segment.key} className={styles.row}>
            <time className={styles.time}>{segmentStart(segment)}</time>
            <ShiftBlock
              segment={segment}
              layout="list"
              onShift={onShift}
              onGap={onGap}
              gapAction={gapAction}
              busy={busy}
            />
          </li>
        ))}
      </ol>
    </section>
  )
}
