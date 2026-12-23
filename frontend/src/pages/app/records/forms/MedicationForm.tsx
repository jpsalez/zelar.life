import TextField from '../../../../components/TextField.tsx'
import type { MedicationData } from '../../../../api/records.ts'

export default function MedicationForm({
  data,
  onChange,
}: {
  data: MedicationData
  onChange: (data: MedicationData) => void
}) {
  return (
    <TextField
      label="Dose"
      value={data.dose}
      onChange={(event) => onChange({ ...data, dose: event.target.value })}
    />
  )
}
