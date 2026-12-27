import type { ReactNode } from 'react'
import CheckWarning from './CheckWarning.tsx'
import styles from './TaskRow.module.css'

type TaskRowProps = {
  time: string
  title: string
  detail?: string[]
  late?: boolean
  warning?: string // há o que conferir no registro
  onOpen: () => void // abre o detalhe
  disabled?: boolean
  selected?: boolean // aberta ao lado, no computador
  trailing?: ReactNode
}

export default function TaskRow({
  time,
  title,
  detail = [],
  late,
  warning,
  onOpen,
  disabled,
  selected,
  trailing,
}: TaskRowProps) {
  return (
    <li className={styles.row} data-selected={selected}>
      <button
        type="button"
        className={styles.body}
        disabled={disabled}
        aria-current={selected || undefined}
        onClick={onOpen}
      >
        <span className={styles.time}>{time}</span>
        <span className={styles.text}>
          {title}
          {detail.map((line) => (
            <small key={line} className={late ? styles.late : ''}>
              {line}
            </small>
          ))}
          {warning && <CheckWarning text={warning} />}
        </span>
      </button>
      {trailing}
    </li>
  )
}
