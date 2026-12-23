import { Droplets } from 'lucide-react'
import type { BathData } from '../../../../api/records.ts'
import { toOptions } from '../../../../utils/radio.ts'
import ChoiceGroup from '../../../../components/ChoiceGroup.tsx'
import TextField from '../../../../components/TextField.tsx'
import { BATH_KINDS } from '../recordLabels.ts'

const KINDS = toOptions(BATH_KINDS)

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
