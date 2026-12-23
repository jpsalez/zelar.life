import type { SleepData } from '../../../../api/records.ts'
import NumberField from './NumberField.tsx'

type SleepFormProps = { data: SleepData; onChange: (data: SleepData) => void }

export default function SleepForm({ data, onChange }: SleepFormProps) {
  return (
    <>
      <NumberField
        required
        label="Horas dormidas"
        unit="h"
        value={data.hours}
        onChange={(hours) => onChange({ ...data, hours: hours ?? 0 })}
      />
      <NumberField
        required
        label="Quantas vezes acordou"
        unit="vezes"
        value={data.wakeUps}
        onChange={(wakeUps) => onChange({ ...data, wakeUps: wakeUps ?? 0 })}
      />
    </>
  )
}
