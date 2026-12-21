import { Droplets } from 'lucide-react'
import type { BathData } from '../../../../api/records.ts'
import ChoiceGroup from '../../../../components/ChoiceGroup.tsx'
import TextField from '../../../../components/TextField.tsx'
import { BATH_KINDS, toOptions } from '../recordLabels.ts'

const KINDS = toOptions(BATH_KINDS)
const OUTCOMES: { value: BathData['outcome']; label: string }[] = [
  { value: 'done', label: 'Feito' },
  { value: 'refused', label: 'Recusou' },
]

type BathFormProps = { data: BathData; onChange: (data: BathData) => void }

export default function BathForm({ data, onChange }: BathFormProps) {
  return (
    <>
      <ChoiceGroup
        label="Tipo de banho"
        options={KINDS}
        value={data.kind}
        onChange={(kind) => onChange({ ...data, kind })}
      />
      <ChoiceGroup
        label="Como foi"
        options={OUTCOMES}
        value={data.outcome}
        onChange={(outcome) => onChange({ ...data, outcome })}
      />
      <TextField
        label="Pele (opcional)"
        icon={Droplets}
        placeholder="Vermelhidão, ferida..."
        value={data.skin ?? ''}
        onChange={(event) => onChange({ ...data, skin: event.target.value })}
      />
    </>
  )
}
