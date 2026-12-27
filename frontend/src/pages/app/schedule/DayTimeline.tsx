import type { Schedule } from '../../../api/schedule.ts'
import styles from './DayTimeline.module.css'
import { daySegments } from './dates.ts'
import ShiftBlock, { type BlockActions } from './ShiftBlock.tsx'

type DayTimelineProps = BlockActions & {
  day: string
  schedule: Schedule
  // Também o turno que veio da noite anterior.
  withContinued: boolean
}

// Celular: os turnos e os vagos do dia.
export default function DayTimeline({
  day,
  schedule,
  withContinued,
  ...actions
}: DayTimelineProps) {
  const segments = daySegments(day, schedule.shifts, schedule.gaps).filter(
    ({ continued }) => withContinued || !continued,
  )
  if (segments.length === 0) {
    return <p className={styles.empty}>Nenhum turno</p>
  }

  return (
    <ol className={styles.list}>
      {segments.map((segment) => (
        <li key={segment.key}>
          <ShiftBlock segment={segment} layout="list" {...actions} />
        </li>
      ))}
    </ol>
  )
}
