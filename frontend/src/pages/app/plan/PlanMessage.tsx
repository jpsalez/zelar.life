import type { ReactNode } from 'react'
import styles from './PlanMessage.module.css'

type PlanMessageProps = {
  title: string
  text?: string
  alert?: boolean
  children?: ReactNode // os botões
}

// Vazio ou erro de uma aba: um título, uma frase e, se couber, as ações.
export default function PlanMessage({
  title,
  text,
  alert = false,
  children,
}: PlanMessageProps) {
  return (
    <div className={styles.message} role={alert ? 'alert' : undefined}>
      <h2 className={styles.title}>{title}</h2>
      {text && <p className={styles.text}>{text}</p>}
      {children && <div className={styles.actions}>{children}</div>}
    </div>
  )
}
