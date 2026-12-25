import { useState } from 'react'
import type { ReportType } from '../../../api/reports.ts'
import patientStyles from '../patient/Patient.module.css'
import PlanRow from '../plan/PlanRow.tsx'
import { REPORT_TYPES, typeLabel } from './labels.ts'
import styles from './Report.module.css'
import ReportPeriod from './ReportPeriod.tsx'

// Uma decisão por vez: o tipo e depois o período.
export default function NewReport() {
  const [type, setType] = useState<ReportType | null>(null)

  if (!type) {
    return (
      <ul className={styles.rows}>
        {REPORT_TYPES.map(({ value, label, text, icon }) => (
          <PlanRow
            key={value}
            title={label}
            lines={[text]}
            icon={icon}
            onOpen={() => setType(value)}
          />
        ))}
      </ul>
    )
  }

  return (
    <>
      <button
        type="button"
        className={patientStyles.textButton}
        onClick={() => setType(null)}
      >
        Trocar o tipo
      </button>
      <h2>{typeLabel(type)}</h2>
      <ReportPeriod type={type} />
    </>
  )
}
