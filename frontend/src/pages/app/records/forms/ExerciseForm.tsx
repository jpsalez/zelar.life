import { PenLine } from 'lucide-react'
import type { ExerciseData } from '../../../../api/records.ts'
import TextField from '../../../../components/TextField.tsx'
import NumberField from './NumberField.tsx'

type ExerciseFormProps = {
  data: ExerciseData
  onChange: (data: ExerciseData) => void
}

export default function ExerciseForm({ data, onChange }: ExerciseFormProps) {
  return (
    <>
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
