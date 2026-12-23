import { addDays, parseISODate, todayISO } from '../../../utils/date.ts'
import styles from './Assistant.module.css'

const weekdayFormat = new Intl.DateTimeFormat('pt-BR', {
  weekday: 'short',
  day: 'numeric',
  month: 'short',
})

function dayLabel(date: string) {
  const today = todayISO()
  if (date === today) return 'Hoje'
  if (date === addDays(today, -1)) return 'Ontem'
  return weekdayFormat.format(parseISODate(date)).replace(/[.,]| de/g, '')
}

export default function DayDivider({ date }: { date: string }) {
  return <p className={styles.divider}>{dayLabel(date)}</p>
}
