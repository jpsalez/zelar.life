import { ChevronDown } from 'lucide-react'
import { type ReactNode, useId, useState } from 'react'
import styles from './PlanSection.module.css'

type PlanSectionProps = {
  title: string
  count?: number
  // Recolhida até a pessoa abrir (ex.: "Suspensas").
  collapsible?: boolean
  action?: ReactNode // botão ao lado do título
  children: ReactNode // os <li> da lista
}

export default function PlanSection({
  title,
  count,
  collapsible = false,
  action,
  children,
}: PlanSectionProps) {
  const [open, setOpen] = useState(!collapsible)
  const listId = useId()
  const heading = count === undefined ? title : `${title} · ${count}`

  return (
    <section className={styles.section}>
      {collapsible ? (
        <h2 className={styles.heading}>
          <button
            type="button"
            className={`label ${styles.toggle}`}
            aria-expanded={open}
            aria-controls={listId}
            onClick={() => setOpen(!open)}
          >
            {heading}
            <ChevronDown
              size={22}
              aria-hidden
              className={open ? styles.open : ''}
            />
          </button>
        </h2>
      ) : (
        <div className={styles.titleRow}>
          <h2 className={`label ${styles.heading}`}>{heading}</h2>
          {action}
        </div>
      )}
      {open && (
        <ul id={listId} className={styles.list}>
          {children}
        </ul>
      )}
    </section>
  )
}
