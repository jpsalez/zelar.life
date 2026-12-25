import type { Task } from '../../../api/records.ts'
import { openTasks } from '../records/recordData.ts'
import styles from './DayAlerts.module.css'

// As atrasadas (em âmbar) e o que é "se necessário" com o quanto já foi usado.
// No celular só as atrasadas aparecem.
export default function DayAlerts({ tasks }: { tasks: Task[] | null }) {
  if (!tasks) return null
  const late = openTasks(tasks).filter(({ status }) => status === 'late')
  const asNeeded = tasks.flatMap(({ id, title, asNeeded }) =>
    asNeeded
      ? [
          {
            id,
            text: `${title} · ${asNeeded.takenLast24h} de ${asNeeded.maxPerDay} em 24 h`,
          },
        ]
      : [],
  )

  return (
    <section className={`${styles.alerts} ${late.length ? '' : styles.calm}`}>
      <h2 className="label">Alertas do dia</h2>
      {late.map(({ id, title }) => (
        <p key={id} className={`${styles.alert} ${styles.late}`}>
          {title} atrasada
        </p>
      ))}
      {asNeeded.map(({ id, text }) => (
        <p key={id} className={`${styles.alert} ${styles.info}`}>
          {text}
        </p>
      ))}
      {late.length === 0 && (
        <p className={`${styles.alert} ${styles.info}`}>Nada atrasado.</p>
      )}
    </section>
  )
}
