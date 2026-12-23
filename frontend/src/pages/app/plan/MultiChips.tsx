import type { Option } from '../../../utils/radio.ts'
import styles from './Chips.module.css'

type MultiChipsProps<T extends string> = {
  label: string
  options: Option<T>[]
  values: T[]
  onChange: (values: T[]) => void
}

// Várias escolhas em pílulas, cada uma um botão que liga e desliga.
export default function MultiChips<T extends string>({
  label,
  options,
  values,
  onChange,
}: MultiChipsProps<T>) {
  return (
    <div className={styles.field}>
      <span className="label">{label}</span>
      <div role="group" aria-label={label} className={styles.group}>
        {options.map((option) => {
          const selected = values.includes(option.value)
          return (
            <button
              key={option.value}
              type="button"
              aria-pressed={selected}
              className={styles.chip}
              onClick={() =>
                onChange(
                  selected
                    ? values.filter((value) => value !== option.value)
                    : [...values, option.value],
                )
              }
            >
              {option.label}
            </button>
          )
        })}
      </div>
    </div>
  )
}
