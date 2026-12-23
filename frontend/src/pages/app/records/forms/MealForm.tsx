import { Utensils } from 'lucide-react'
import type { MealData } from '../../../../api/records.ts'
import { toOptions } from '../../../../utils/radio.ts'
import ChoiceGroup from '../../../../components/ChoiceGroup.tsx'
import TextField from '../../../../components/TextField.tsx'
import { MEAL_AMOUNTS } from '../recordLabels.ts'
import NumberField from './NumberField.tsx'

const AMOUNTS = toOptions(MEAL_AMOUNTS)
const FLUIDS = ['100', '200', '300'].map((ml) => ({
  value: ml,
  label: `${ml} ml`,
}))

type MealFormProps = { data: MealData; onChange: (data: MealData) => void }

export default function MealForm({ data, onChange }: MealFormProps) {
  const fluids = String(data.fluidsMl)

  return (
    <>
      <TextField
        label="O que comeu"
        icon={Utensils}
        value={data.food}
        onChange={(event) => onChange({ ...data, food: event.target.value })}
      />
      <ChoiceGroup
        label="Quanto comeu"
        options={AMOUNTS}
        value={data.accepted}
        onChange={(accepted) => onChange({ ...data, accepted })}
      />
      <ChoiceGroup
        compact
        label="Líquidos"
        options={FLUIDS}
        value={FLUIDS.some(({ value }) => value === fluids) ? fluids : null}
        onChange={(ml) => onChange({ ...data, fluidsMl: Number(ml) })}
      />
      <NumberField
        label="Outro valor"
        unit="ml"
        value={data.fluidsMl || undefined}
        onChange={(fluidsMl) => onChange({ ...data, fluidsMl: fluidsMl ?? 0 })}
      />
    </>
  )
}
