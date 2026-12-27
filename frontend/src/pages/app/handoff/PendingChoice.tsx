import type { Pending, PendingDecision } from '../../../api/handoff.ts'
import ChoiceGroup from '../../../components/ChoiceGroup.tsx'
import FormError from '../../../components/FormError.tsx'
import { formatClock } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import ReasonField from '../records/forms/ReasonField.tsx'
import styles from './Handoff.module.css'

type PendingChoiceProps = {
  pending: Pending
  receiver: string
  // Ausente: passa para o próximo.
  reason: string | undefined
  asked: boolean // tentou encerrar: o motivo vazio é cobrado aqui
  onChange: (reason: string | undefined) => void
}

export default function PendingChoice({
  pending: { title, dueAt, kind },
  receiver,
  reason,
  asked,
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

  const missing = reason !== undefined && !reason.trim()
  const label = `${title}, era para ${formatClock(new Date(dueAt))}`
  const options: { value: PendingDecision['decision']; label: string }[] = [
    { value: 'pass', label: `Passar para ${receiver}` },
    { value: 'wontDo', label: 'Não será feito' },
  ]
  return (
    <li className={styles.item} data-missing={missing || undefined}>
      <ChoiceGroup
        compact
        label={label}
        options={options}
        value={reason === undefined ? 'pass' : 'wontDo'}
        onChange={(value) => onChange(value === 'pass' ? undefined : '')}
      />
      {reason !== undefined && (
        <>
          <ReasonField
            label={`Motivo: ${title}`}
            value={reason}
            onChange={(next) =>
              onChange(typeof next === 'function' ? next(reason) : next)
            }
          />
          <FormError
            message={
              asked && missing ? 'Escreva o motivo para encerrar o turno.' : ''
            }
          />
        </>
      )}
    </li>
  )
}
