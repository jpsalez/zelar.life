import type { ReactNode } from 'react'
import styles from './Report.module.css'

type ReportCardProps = {
  title: string
  action?: ReactNode // botão ao lado do título
  children: ReactNode // os <li> da lista
}

export default function ReportCard({
  title,
  action,
  children,
}: ReportCardProps) {
  return (
    <section className="card">
      <div className={styles.cardHead}>
        <h2>{title}</h2>
        {action}
      </div>
      <ul className={styles.cardList}>{children}</ul>
    </section>
  )
}
