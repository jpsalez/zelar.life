import { useId } from 'react'
import styles from './QuickReasons.module.css'

type QuickReasonsProps = {
  label: string
  options: string[]
  value: string
  onChange: (value: string) => void
}

// Respostas prontas em pílula, que só preenchem o motivo.
export default function QuickReasons({
  label,
  options,
  value,
  onChange,
}: QuickReasonsProps) {
  const labelId = useId()

  return (
    <div className={styles.field}>
      <p id={labelId} className={styles.label}>
        {label}
      </p>
      <div className={styles.chips} role="group" aria-labelledby={labelId}>
        {options.map((phrase) => (
          <button
            key={phrase}
            type="button"
            className={styles.chip}
            aria-pressed={value === phrase}
            onClick={() => onChange(phrase)}
          >
            {phrase}
          </button>
        ))}
      </div>
    </div>
  )
}
