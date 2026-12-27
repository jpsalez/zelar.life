import { ChevronLeft, ChevronRight } from 'lucide-react'
import type { ReactNode } from 'react'
import { addDays } from '../../../utils/date.ts'
import styles from './DayNavigator.module.css'

type DayNavigatorProps = {
  date: string
  onChange: (date: string) => void
  children?: ReactNode // computador: a data, entre os botões
}

// Os dois botões redondos "dia anterior" e "próximo dia".
export default function DayNavigator({
  date,
  onChange,
  children,
}: DayNavigatorProps) {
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
      {children}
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
