import TextField from '../../../../components/TextField.tsx'
import type { MedicationData } from '../../../../api/records.ts'

// O nome só se escreve no remédio fora do plano; o da tarefa já tem o dele.
export default function MedicationForm({
  data,
  onChange,
}: {
  data: MedicationData
  onChange: (data: MedicationData) => void
}) {
  return (
    <>
      {data.name !== undefined && (
        <TextField
          required
          label="Remédio"
          hint="Para remédio que não está no plano"
          placeholder="Ex.: Dipirona"
          maxLength={100}
          value={data.name}
          onChange={(event) => onChange({ ...data, name: event.target.value })}
        />
      )}
      <TextField
        label="Dose"
        placeholder={data.name === undefined ? undefined : 'Ex.: 500 mg'}
        value={data.dose}
        onChange={(event) => onChange({ ...data, dose: event.target.value })}
      />
    </>
  )
}
