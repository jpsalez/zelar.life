import type { ReactNode } from 'react'
import styles from './ShiftForm.module.css'

// Rótulo em cima, campo embaixo. O controle vem como filho.
export default function FormField({
  label,
  children,
}: {
  label: string
  children: ReactNode
}) {
  return (
    <label className={styles.field}>
      {label}
      {children}
    </label>
  )
}
