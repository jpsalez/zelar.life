import { ChevronLeft, ChevronRight, Plus } from 'lucide-react'
import Segmented from '../../../components/Segmented.tsx'
import type { Option } from '../../../utils/radio.ts'
import styles from './ScheduleHeader.module.css'
import type { View } from './dates.ts'

type ScheduleHeaderProps = {
  view: View
  onView: (view: View) => void
  title: string // o período: "21 – 27 dez"
  onStep: (direction: 1 | -1) => void
  onToday: () => void
  onAdd?: () => void // só o responsável
}

const VIEWS: Option<View>[] = [
  { value: 'week', label: 'Semana' },
  { value: 'month', label: 'Mês' },
]

export default function ScheduleHeader({
  view,
  onView,
  title,
  onStep,
  onToday,
  onAdd,
}: ScheduleHeaderProps) {
  return (
    <header className={styles.head}>
      <h1 className={styles.title}>Escala</h1>
      {onAdd && (
        <button
          type="button"
          className={`button ${styles.add}`}
          onClick={onAdd}
        >
          <Plus size={22} aria-hidden />
          Turno
        </button>
      )}
      <div className={styles.view}>
        <Segmented
          label="Visão da escala"
          options={VIEWS}
          value={view}
          onChange={onView}
        />
      </div>
      <div className={styles.nav}>
        <button
          type="button"
          className={styles.arrow}
          aria-label={view === 'week' ? 'Semana anterior' : 'Mês anterior'}
          onClick={() => onStep(-1)}
        >
          <ChevronLeft size={24} aria-hidden />
        </button>
        <h2 className={styles.period} aria-live="polite">
          {title}
        </h2>
        <button
          type="button"
          className={styles.arrow}
          aria-label={view === 'week' ? 'Próxima semana' : 'Próximo mês'}
          onClick={() => onStep(1)}
        >
          <ChevronRight size={24} aria-hidden />
        </button>
      </div>
      <button
        type="button"
        className={`button ${styles.today}`}
        onClick={onToday}
      >
        Hoje
      </button>
    </header>
  )
}
