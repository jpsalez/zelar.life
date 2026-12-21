import { Check } from 'lucide-react'
import { useId } from 'react'
import { type Option, radioKeyHandler } from '../utils/radio.ts'
import styles from './ChoiceGroup.module.css'

type ChoiceGroupProps<T extends string> = {
  label: string
  options: Option<T>[]
  value: T | null
  onChange: (value: T) => void
  compact?: boolean
}

// Botões grandes de escolha única, um grupo de rádio.
export default function ChoiceGroup<T extends string>({
  label,
  options,
  value,
  onChange,
  compact = false,
}: ChoiceGroupProps<T>) {
  const labelId = useId()
  const values = options.map((option) => option.value)

  return (
    <div className={styles.field}>
      <span className={styles.label} id={labelId}>
        {label}
      </span>
      <div
        role="radiogroup"
        aria-labelledby={labelId}
        className={styles.group}
        onKeyDown={radioKeyHandler(values, value, onChange)}
      >
        {options.map((option, index) => {
          const selected = option.value === value
          return (
            <button
              key={option.value}
              type="button"
              role="radio"
              aria-checked={selected}
              tabIndex={selected || (value === null && index === 0) ? 0 : -1}
              className={
                compact ? `${styles.choice} ${styles.compact}` : styles.choice
              }
              onClick={() => onChange(option.value)}
            >
              {selected && <Check size={18} aria-hidden />}
              {option.label}
            </button>
          )
        })}
      </div>
    </div>
  )
}
