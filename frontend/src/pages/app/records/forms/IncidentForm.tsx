import { PenLine } from 'lucide-react'
import type { IncidentData } from '../../../../api/records.ts'
import { toOptions } from '../../../../utils/radio.ts'
import ChoiceGroup from '../../../../components/ChoiceGroup.tsx'
import TextField from '../../../../components/TextField.tsx'
import { INCIDENT_CATEGORIES, SEVERITIES } from '../recordLabels.ts'

const CATEGORIES = toOptions(INCIDENT_CATEGORIES)
const LEVELS = toOptions(SEVERITIES)

type IncidentFormProps = {
  data: IncidentData
  onChange: (data: IncidentData) => void
}

export default function IncidentForm({ data, onChange }: IncidentFormProps) {
  return (
    <>
      <ChoiceGroup
        label="Tipo"
        options={CATEGORIES}
        value={data.category}
        onChange={(category) => onChange({ ...data, category })}
      />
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
