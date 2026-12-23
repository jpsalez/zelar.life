import { PenLine } from 'lucide-react'
import type { IncidentData } from '../../../../api/records.ts'
import { toOptions } from '../../../../utils/radio.ts'
import ChoiceGroup from '../../../../components/ChoiceGroup.tsx'
import TextField from '../../../../components/TextField.tsx'
import { SEVERITIES } from '../recordLabels.ts'

const LEVELS = toOptions(SEVERITIES)

type IncidentFormProps = {
  data: IncidentData
  onChange: (data: IncidentData) => void
}

export default function IncidentForm({ data, onChange }: IncidentFormProps) {
  return (
    <>
      <TextField
        required
        label="O que aconteceu"
        icon={PenLine}
        value={data.description}
        onChange={(event) =>
          onChange({ ...data, description: event.target.value })
        }
      />
      <ChoiceGroup
        label="Gravidade"
        options={LEVELS}
        value={data.severity}
        onChange={(severity) => onChange({ ...data, severity })}
      />
      <TextField
        label="O que foi feito (opcional)"
        icon={PenLine}
        value={data.actionTaken ?? ''}
        onChange={(event) =>
          onChange({ ...data, actionTaken: event.target.value })
        }
      />
    </>
  )
}
