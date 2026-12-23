import { ChevronLeft, ChevronRight } from 'lucide-react'
import { addDays } from '../../../utils/date.ts'
import styles from './DayNavigator.module.css'

type DayNavigatorProps = { date: string; onChange: (date: string) => void }

// Os dois botões redondos "dia anterior" e "próximo dia".
export default function DayNavigator({ date, onChange }: DayNavigatorProps) {
  return (
    <div className={styles.navigator}>
      <button
        type="button"
        className={styles.arrow}
        aria-label="Dia anterior"
        onClick={() => onChange(addDays(date, -1))}
      >
        <ChevronLeft size={24} aria-hidden />
      </button>
      <button
        type="button"
        className={styles.arrow}
        aria-label="Próximo dia"
        onClick={() => onChange(addDays(date, 1))}
      >
        <ChevronRight size={24} aria-hidden />
      </button>
    </div>
  )
}
