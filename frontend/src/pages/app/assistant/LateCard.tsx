import { TriangleAlert } from 'lucide-react'
import { Link } from 'react-router'
import type { Task } from '../../../api/records.ts'
import { SCREENS } from '../navigation.ts'
import styles from './Assistant.module.css'

export default function LateCard({ task }: { task: Task }) {
  return (
    <section className={styles.card}>
      <p className={styles.withIcon}>
        <TriangleAlert size={18} className={styles.warning} aria-hidden />
        Atrasada: {task.title}
        {task.time && `, das ${task.time}`}.
      </p>
      <div className={styles.actions}>
        <Link to={SCREENS.tasks.to} className={`button ${styles.small}`}>
          Ver nas tarefas
        </Link>
      </div>
    </section>
  )
}
