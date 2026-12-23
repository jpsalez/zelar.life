import type { ReactNode } from 'react'
import styles from './Timeline.module.css'

type TimelineRowProps = {
  time: string
  title: string
  detail?: string[]
  variant?: 'late' | 'done' | 'skipped' | 'event'
  // Com `onOpen` a linha é um botão (abre o detalhe).
  onOpen?: () => void
  disabled?: boolean
  trailing?: ReactNode
}

export default function TimelineRow({
  time,
  title,
  detail = [],
  variant,
  onOpen,
  disabled,
  trailing,
}: TimelineRowProps) {
  const body = (
    <>
      <span className={styles.title}>{title}</span>
      {detail.map((line) => (
        <span key={line} className={styles.detail}>
          {line}
        </span>
      ))}
    </>
  )

  return (
    <li className={`${styles.row} ${variant ? styles[variant] : ''}`}>
      <span className={styles.time}>{time}</span>
      <span className={styles.rail} />
      {onOpen ? (
        <button
          type="button"
          className={styles.body}
          disabled={disabled}
          onClick={onOpen}
        >
          {body}
        </button>
      ) : (
        <div className={styles.body}>{body}</div>
      )}
      {trailing}
    </li>
  )
}
