import type { Pending, PendingDecision } from '../../../api/handoff.ts'
import ChoiceGroup from '../../../components/ChoiceGroup.tsx'
import { formatClock } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import ReasonField from '../records/forms/ReasonField.tsx'
import styles from './Handoff.module.css'

type PendingChoiceProps = {
  pending: Pending
  // Ausente: passa para o próximo.
  reason: string | undefined
  onChange: (reason: string | undefined) => void
}

const OPTIONS: { value: PendingDecision['decision']; label: string }[] = [
  { value: 'pass', label: 'Passar para o próximo' },
  { value: 'wontDo', label: 'Não será feito' },
]

export default function PendingChoice({
  pending: { title, dueAt, kind },
  reason,
  onChange,
}: PendingChoiceProps) {
  if (kind === 'question') {
    return (
      <li className={styles.item}>
        <p>{title}</p>
        <p className={patientStyles.soft}>Segue para o próximo.</p>
      </li>
    )
  }

  const label = `${formatClock(new Date(dueAt))} ${title}`
  return (
    <li className={styles.item}>
      <ChoiceGroup
        compact
        label={label}
        options={OPTIONS}
        value={reason === undefined ? 'pass' : 'wontDo'}
        onChange={(value) => onChange(value === 'pass' ? undefined : '')}
      />
      {reason !== undefined && (
        <ReasonField
          label={`Motivo: ${title}`}
          value={reason}
          onChange={(next) =>
            onChange(typeof next === 'function' ? next(reason) : next)
          }
        />
      )}
    </li>
  )
}
