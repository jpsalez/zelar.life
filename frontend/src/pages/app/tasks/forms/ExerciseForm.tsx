import { PenLine } from 'lucide-react'
import type { ExerciseData } from '../../../../api/records.ts'
import ChoiceGroup from '../../../../components/ChoiceGroup.tsx'
import TextField from '../../../../components/TextField.tsx'
import NumberField from './NumberField.tsx'

const OUTCOMES: { value: ExerciseData['outcome']; label: string }[] = [
  { value: 'done', label: 'Feito' },
  { value: 'refused', label: 'Recusou' },
]

type ExerciseFormProps = {
  data: ExerciseData
  onChange: (data: ExerciseData) => void
}

export default function ExerciseForm({ data, onChange }: ExerciseFormProps) {
  return (
    <>
      <ChoiceGroup
        label="Como foi"
        options={OUTCOMES}
        value={data.outcome}
        onChange={(outcome) => onChange({ ...data, outcome })}
      />
      <NumberField
        label="Duração (opcional)"
        unit="min"
        value={data.minutes}
        onChange={(minutes) => onChange({ ...data, minutes })}
      />
      <TextField
        label="Reação (opcional)"
        icon={PenLine}
        value={data.reaction ?? ''}
        onChange={(event) =>
          onChange({ ...data, reaction: event.target.value })
        }
      />
    </>
  )
}
