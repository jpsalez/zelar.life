import { type Option, radioKeyHandler } from '../../../utils/radio.ts'
import styles from './Chips.module.css'

type ChipsProps<T extends string> = {
  label: string
  options: Option<T>[]
  value: T | null
  onChange: (value: T) => void
  showLabel?: boolean // false quando o título do bloco já diz o mesmo
}

// Escolha única em pílulas, um grupo de rádio.
export default function Chips<T extends string>({
  label,
  options,
  value,
  onChange,
  showLabel = true,
}: ChipsProps<T>) {
  const values = options.map((option) => option.value)

  return (
    <div className={styles.field}>
      {showLabel && <span className="label">{label}</span>}
      <div
        role="radiogroup"
        aria-label={label}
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
              className={styles.chip}
              onClick={() => onChange(option.value)}
            >
              {option.label}
            </button>
          )
        })}
      </div>
    </div>
  )
}
