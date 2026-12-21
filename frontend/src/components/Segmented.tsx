import { type Option, radioKeyHandler } from '../utils/radio.ts'
import styles from './Segmented.module.css'

type SegmentedProps<T extends string> = {
  label: string
  options: Option<T>[]
  value: T
  onChange: (value: T) => void
}

export default function Segmented<T extends string>({
  label,
  options,
  value,
  onChange,
}: SegmentedProps<T>) {
  const values = options.map((option) => option.value)

  return (
    <div
      role="radiogroup"
      aria-label={label}
      className={styles.track}
      onKeyDown={radioKeyHandler(values, value, onChange)}
    >
      {options.map((option) => (
        <button
          key={option.value}
          type="button"
          role="radio"
          aria-checked={option.value === value}
          tabIndex={option.value === value ? 0 : -1}
          className={styles.option}
          onClick={() => onChange(option.value)}
        >
          {option.label}
        </button>
      ))}
    </div>
  )
}
