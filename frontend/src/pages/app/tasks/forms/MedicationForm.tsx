import { PenLine } from 'lucide-react'
import ChoiceGroup from '../../../../components/ChoiceGroup.tsx'
import TextField from '../../../../components/TextField.tsx'
import type { MedicationData } from '../../../../api/records.ts'
import {
  MEDICATION_OUTCOMES,
  MEDICATION_REASONS,
  toOptions,
} from '../recordLabels.ts'

const OUTCOMES = toOptions(MEDICATION_OUTCOMES)
const REASONS = toOptions(MEDICATION_REASONS)

export default function MedicationForm({
  data,
  onChange,
}: {
  data: MedicationData
  onChange: (data: MedicationData) => void
}) {
  return (
    <>
      <ChoiceGroup
        label="O remédio foi dado?"
        options={OUTCOMES}
        value={data.outcome}
        onChange={(outcome) =>
          onChange({
            ...data,
            outcome,
            reason: undefined,
            reasonText: undefined,
          })
        }
      />
      {data.outcome !== 'given' && (
        <ChoiceGroup
          compact
          label="Por quê?"
          options={REASONS}
          value={data.reason ?? null}
          onChange={(reason) => onChange({ ...data, reason })}
        />
      )}
      {data.reason === 'other' && (
        <TextField
          label="Conte o motivo"
          icon={PenLine}
          value={data.reasonText ?? ''}
          onChange={(event) =>
            onChange({ ...data, reasonText: event.target.value })
          }
        />
      )}
      <TextField
        label="Dose"
        value={data.dose}
        onChange={(event) => onChange({ ...data, dose: event.target.value })}
      />
    </>
  )
}
