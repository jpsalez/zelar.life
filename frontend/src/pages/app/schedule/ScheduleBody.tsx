import type { Gap, Schedule } from '../../../api/schedule.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { formatLongDay } from '../../../utils/date.ts'
import type { OnSlot } from './DayColumn.tsx'
import DayStrip from './DayStrip.tsx'
import DayTimeline from './DayTimeline.tsx'
import type { View } from './dates.ts'
import MonthView from './MonthView.tsx'
import styles from './SchedulePage.module.css'
import ScheduleSkeleton from './ScheduleSkeleton.tsx'
import type { BlockActions } from './ShiftBlock.tsx'
import TimeGrid from './TimeGrid.tsx'
import WeekList from './WeekList.tsx'

type ScheduleBodyProps = BlockActions & {
  schedule: Schedule | null
  failed: boolean
  onRetry: () => void
  view: View
  isDesktop: boolean
  days: string[]
  date: string // o dia escolhido
  today: string
  draft?: Gap // o turno que está sendo agendado
  onSelectDay: (day: string) => void
  onOpenDay: (day: string) => void // na visão Dia
  onSlot?: OnSlot // só o responsável
  onPast: () => void
}

// O que a tela mostra sob o cabeçalho: erro, carregando ou a escala.
export default function ScheduleBody({
  schedule,
  failed,
  onRetry,
  view,
  isDesktop,
  days,
  date,
  today,
  draft,
  onSelectDay,
  onOpenDay,
  onSlot,
  onPast,
  ...actions
}: ScheduleBodyProps) {
  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não foi possível carregar a escala."
        onRetry={onRetry}
      />
    )
  }
  if (!schedule) return <ScheduleSkeleton />

  if (view === 'month') {
    return (
      <>
        <MonthView
          days={days}
          month={date.slice(0, 7)}
          today={today}
          selected={isDesktop ? undefined : date}
          schedule={schedule}
          onSelect={isDesktop ? onOpenDay : onSelectDay}
          onShift={actions.onShift}
          onGap={actions.onGap}
        />
        {!isDesktop && (
          <section className={styles.selectedDay}>
            <h2>{formatLongDay(date)}</h2>
            <DayTimeline
              day={date}
              schedule={schedule}
              withContinued
              {...actions}
            />
          </section>
        )}
      </>
    )
  }
  if (view === 'week' && !isDesktop) {
    return (
      <WeekList
        days={days}
        today={today}
        schedule={schedule}
        onOpenDay={onOpenDay}
        {...actions}
      />
    )
  }
  return (
    <>
      {view === 'day' && (
        <DayStrip
          days={days}
          today={today}
          selected={date}
          gaps={schedule.gaps}
          onSelect={onSelectDay}
        />
      )}
      <TimeGrid
        days={view === 'day' ? [date] : days}
        today={today}
        schedule={schedule}
        draft={draft}
        onSlot={onSlot}
        onPast={onPast}
        {...actions}
      />
    </>
  )
}
