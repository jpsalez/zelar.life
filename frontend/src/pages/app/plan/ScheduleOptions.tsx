import { CONDITION_LABELS } from '../../../utils/planText.ts'
import { toOptions } from '../../../utils/radio.ts'
import Chips from './Chips.tsx'
import DaysFields from './DaysFields.tsx'
import type { MedicationDraft } from './medicationDraft.ts'
import ToleranceField from './ToleranceField.tsx'

type ScheduleOptionsProps = {
  draft: MedicationDraft
  onChange: (patch: Partial<MedicationDraft>) => void
}

const CONDITIONS = toOptions(CONDITION_LABELS)

// Dias, comida e tolerância; não valem para "se necessário".
export default function ScheduleOptions({
  draft,
  onChange,
}: ScheduleOptionsProps) {
  return (
    <>
      <DaysFields
        label="Dias"
        days={draft.days}
        onChange={(days) => onChange({ days })}
      />
      <Chips
        label="Junto com a comida"
        options={CONDITIONS}
        value={draft.condition}
        onChange={(condition) => onChange({ condition })}
      />
      <ToleranceField
        value={draft.lateToleranceMinutes}
        onChange={(lateToleranceMinutes) => onChange({ lateToleranceMinutes })}
      />
    </>
  )
}
