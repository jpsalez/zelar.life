import type { ReactNode } from 'react'
import styles from './Timeline.module.css'

// A régua do dia: hora, trilho e conteúdo. Usada em Tarefas.
export default function Timeline({ children }: { children: ReactNode }) {
  return <ul className={styles.timeline}>{children}</ul>
}
