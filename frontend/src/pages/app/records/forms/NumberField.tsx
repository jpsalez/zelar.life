import { OctagonAlert, TriangleAlert } from 'lucide-react'
import { useId } from 'react'
import type { VitalsRange } from '../../../../api/records.ts'
import { vitalLevel } from '../vitals.ts'
import styles from './NumberField.module.css'

type NumberFieldProps = {
  label: string
  unit?: string
  value: number | undefined
  onChange: (value: number | undefined) => void
  range?: VitalsRange
  min?: number
  required?: boolean
}

const WARNINGS = {
  low: 'Abaixo do normal',
  high: 'Acima do normal',
  critical: 'Faixa crítica',
}

// Campo numérico com a unidade dentro; avisa quando o valor sai da faixa.
export default function NumberField({
  label,
  unit,
  value,
  onChange,
  range,
  min = 0,
  required,
}: NumberFieldProps) {
  const id = useId()
  const level = vitalLevel(value, range)

  return (
    <div className={styles.field} data-level={level}>
      <label htmlFor={id} className={styles.label}>
        {label}
      </label>
      <div className={styles.control}>
        <input
          id={id}
          type="number"
          inputMode="decimal"
          step="any"
          min={min}
          required={required}
          className={styles.input}
          value={value ?? ''}
          aria-describedby={level === 'ok' ? undefined : `${id}-warning`}
          onChange={(event) =>
            onChange(
              event.target.value === ''
                ? undefined
                : Number(event.target.value),
            )
          }
        />
        {unit && <span className={styles.unit}>{unit}</span>}
      </div>
      {level !== 'ok' && (
        <p id={`${id}-warning`} className={styles.warning} role="status">
          {level === 'critical' ? (
            <OctagonAlert size={16} aria-hidden />
          ) : (
            <TriangleAlert size={16} aria-hidden />
          )}
          {WARNINGS[level]}
        </p>
      )}
    </div>
  )
}
