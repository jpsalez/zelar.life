import type { ReactNode } from 'react'
import styles from './Supplies.module.css'

type SupplyGroupProps = { title: string; children: ReactNode }

export default function SupplyGroup({ title, children }: SupplyGroupProps) {
  return (
    <section>
      <h2 className={styles.heading}>{title}</h2>
      <ul className={`card ${styles.list} ${styles.group}`}>{children}</ul>
    </section>
  )
}
