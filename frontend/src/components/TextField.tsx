import type { LucideIcon } from 'lucide-react'
import { useId, type InputHTMLAttributes, type ReactNode } from 'react'
import styles from './TextField.module.css'

type TextFieldProps = InputHTMLAttributes<HTMLInputElement> & {
  label: string
  icon?: LucideIcon
  hint?: string
  action?: ReactNode
}

export default function TextField({
  label,
  icon: Icon,
  hint,
  action,
  ...inputProps
}: TextFieldProps) {
  const id = useId()
  const hintId = `${id}-hint`

  return (
    <div className={styles.field}>
      <label htmlFor={id} className={styles.label}>
        {label}
      </label>
      <div className={styles.control}>
        {Icon && <Icon aria-hidden size={20} className={styles.icon} />}
        <input
          id={id}
          className={Icon ? styles.input : `${styles.input} ${styles.plain}`}
          aria-describedby={hint ? hintId : undefined}
          {...inputProps}
        />
        {action}
      </div>
      {hint && (
        <p id={hintId} className={styles.hint}>
          {hint}
        </p>
      )}
    </div>
  )
}
