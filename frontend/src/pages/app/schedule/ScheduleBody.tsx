import type { Gap, Schedule, Shift } from '../../../api/schedule.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import DayTimeline from './DayTimeline.tsx'
import type { View } from './dates.ts'
import MonthView from './MonthView.tsx'
import ScheduleSkeleton from './ScheduleSkeleton.tsx'
import WeekGrid from './WeekGrid.tsx'
import WeekStrip from './WeekStrip.tsx'

type ScheduleBodyProps = {
  schedule: Schedule | null
  failed: boolean
  onRetry: () => void
  view: View
  isDesktop: boolean
  days: string[]
  date: string // o dia escolhido (celular)
  today: string
  busy: boolean
  gapAction: string
  onSelectDay: (day: string) => void
  onShift: (shift: Shift, anchor: HTMLElement) => void
  onGap?: (gap: Gap, anchor: HTMLElement) => void
  onCreate?: () => void // só o responsável
}

// O que a tela mostra sob o cabeçalho: erro, carregando, vazio ou a escala.
export default function ScheduleBody({
  schedule,
  failed,
  onRetry,
  view,
  isDesktop,
  days,
  date,
  today,
  busy,
  gapAction,
  onSelectDay,
  onShift,
  onGap,
  onCreate,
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
  if (schedule.shifts.length === 0) {
    return (
      <>
        <StatusMessage kind="empty" message="Nenhum turno ainda." />
        {onCreate && (
          <button type="button" className="button" onClick={onCreate}>
            Criar primeiro turno
          </button>
        )}
      </>
    )
  }

  const timeline = (
    <DayTimeline
      day={date}
      schedule={schedule}
      busy={busy}
      gapAction={gapAction}
      onShift={onShift}
      onGap={onGap}
    />
  )
  if (view === 'month') {
    return (
      <>
        <MonthView
          days={days}
          month={date.slice(0, 7)}
          today={today}
          selected={isDesktop ? undefined : date}
          schedule={schedule}
          onSelect={onSelectDay}
          onShift={onShift}
          onGap={onGap}
        />
        {!isDesktop && timeline}
      </>
    )
  }
  if (isDesktop) {
    return (
      <WeekGrid
        days={days}
        today={today}
        schedule={schedule}
        busy={busy}
        gapAction={gapAction}
        onShift={onShift}
        onGap={onGap}
      />
    )
  }
  return (
    <>
      <WeekStrip
        days={days}
        today={today}
        selected={date}
        gaps={schedule.gaps}
        onSelect={onSelectDay}
      />
      {timeline}
    </>
  )
}
