import type { Ref } from 'react'
import { type Option, radioKeyHandler } from '../utils/radio.ts'
import styles from './Segmented.module.css'

type SegmentedProps<T extends string> = {
  label: string
  options: Option<T>[]
  value: T
  onChange: (value: T) => void
  selectedRef?: Ref<HTMLButtonElement> // para devolver o foco à opção marcada
}

export default function Segmented<T extends string>({
  label,
  options,
  value,
  onChange,
  selectedRef,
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
          ref={option.value === value ? selectedRef : undefined}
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
