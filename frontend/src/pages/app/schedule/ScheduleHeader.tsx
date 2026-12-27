import { ChevronLeft, ChevronRight, Plus } from 'lucide-react'
import Segmented from '../../../components/Segmented.tsx'
import type { Option } from '../../../utils/radio.ts'
import TalkButton from '../assistant/TalkButton.tsx'
import styles from './ScheduleHeader.module.css'
import type { View } from './dates.ts'

type ScheduleHeaderProps = {
  isDesktop: boolean
  view: View
  onView: (view: View) => void
  title: string // "Escala" ou, no celular, o nome do mês
  period: string // "21 a 27 de dezembro"
  onStep: (direction: 1 | -1) => void
  onToday: () => void
  onAdd?: () => void // só o responsável
}

const VIEWS: Option<View>[] = [
  { value: 'day', label: 'Dia' },
  { value: 'week', label: 'Semana' },
  { value: 'month', label: 'Mês' },
]

const STEP_LABELS: Record<View, [string, string]> = {
  day: ['Dia anterior', 'Próximo dia'],
  week: ['Semana anterior', 'Próxima semana'],
  month: ['Mês anterior', 'Próximo mês'],
}

export default function ScheduleHeader({
  isDesktop,
  view,
  onView,
  title,
  period,
  onStep,
  onToday,
  onAdd,
}: ScheduleHeaderProps) {
  const [previousLabel, nextLabel] = STEP_LABELS[view]
  const previous = (
    <button
      type="button"
      className={styles.arrow}
      aria-label={previousLabel}
      onClick={() => onStep(-1)}
    >
      <ChevronLeft size={22} aria-hidden />
    </button>
  )
  const next = (
    <button
      type="button"
      className={styles.arrow}
      aria-label={nextLabel}
      onClick={() => onStep(1)}
    >
      <ChevronRight size={22} aria-hidden />
    </button>
  )
  const views = (
    <div className={styles.view}>
      <Segmented
        label="Visão da escala"
        options={VIEWS}
        value={view}
        onChange={onView}
      />
    </div>
  )
  const today = (
    <button
      type="button"
      className={`button button-secondary ${styles.action} ${styles.today}`}
      onClick={onToday}
    >
      Hoje
    </button>
  )
  const add = onAdd && (
    <button
      type="button"
      className={`button ${isDesktop ? '' : 'button-secondary'} ${styles.action}`}
      onClick={onAdd}
    >
      <Plus size={18} aria-hidden />
      {isDesktop ? 'Novo turno' : 'Turno'}
    </button>
  )

  if (!isDesktop) {
    return (
      <header className={styles.head}>
        <h1 className={styles.title}>{title}</h1>
        {today}
        {add}
        <div className={styles.nav}>
          {previous}
          {views}
          {next}
        </div>
      </header>
    )
  }
  return (
    <header className={styles.head}>
      <h1 className={styles.title}>{title}</h1>
      {today}
      <div className={styles.nav}>
        {previous}
        {next}
        <h2 className={styles.period} aria-live="polite">
          {period}
        </h2>
      </div>
      {views}
      <TalkButton place="head" />
      {add}
    </header>
  )
}
