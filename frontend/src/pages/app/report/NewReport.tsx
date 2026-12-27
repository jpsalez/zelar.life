import { useState } from 'react'
import type { ReportType } from '../../../api/reports.ts'
import { REPORT_TYPES } from './labels.ts'
import styles from './Report.module.css'
import ReportPeriod from './ReportPeriod.tsx'

type NewReportProps = {
  onSaved?: () => void // um relatório entrou na lista, mesmo cancelado tarde demais
}

// O tipo e o período juntos: numa folha no celular, ao lado da lista no computador.
export default function NewReport({ onSaved }: NewReportProps) {
  const [type, setType] = useState<ReportType>('doctor')

  return (
    <ReportPeriod type={type} onSaved={onSaved}>
      <fieldset className={styles.types} aria-label="Tipo de relatório">
        {REPORT_TYPES.map(({ value, label, text }) => (
          <label key={value}>
            <span>
              <strong>{label}</strong>
              <small>{text}</small>
            </span>
            <input
              type="radio"
              name="type"
              checked={type === value}
              onChange={() => setType(value)}
            />
          </label>
        ))}
      </fieldset>
    </ReportPeriod>
  )
}
