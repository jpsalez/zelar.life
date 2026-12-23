import { ChevronDown } from 'lucide-react'
import type { ReactNode } from 'react'
import styles from './Field.module.css'

type FieldProps = {
  label: string
  select?: boolean
  children: ReactNode // o <input> ou <select>
}

// Campo só com linha inferior: rótulo em caixa alta e o controle embaixo.
export default function Field({ label, select = false, children }: FieldProps) {
  return (
    <label className={styles.field}>
      <span className="label">{label}</span>
      <span className={styles.control}>
        {children}
        {select && (
          <ChevronDown aria-hidden size={20} className={styles.chevron} />
        )}
      </span>
    </label>
  )
}
