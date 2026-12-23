import type { ReactNode } from 'react'
import styles from './PlanForm.module.css'

// Um bloco do formulário, com o título ("O quê", "Quando").
export default function FormSection({
  title,
  children,
}: {
  title: string
  children: ReactNode
}) {
  return (
    <section className={styles.section}>
      <h3 className={styles.heading}>{title}</h3>
      {children}
    </section>
  )
}
