import type { EffectiveChoice } from '../../../utils/date.ts'
import Field from './Field.tsx'

type EffectiveFromProps = {
  value: EffectiveChoice
  onChange: (value: EffectiveChoice) => void
}

// "Vale a partir de": no fim de todo formulário que muda o plano.
export default function EffectiveFrom({ value, onChange }: EffectiveFromProps) {
  return (
    <Field label="Vale a partir de" select>
      <select
        value={value}
        onChange={(event) => onChange(event.target.value as EffectiveChoice)}
      >
        <option value="now">Agora</option>
        <option value="tomorrow">Amanhã</option>
      </select>
    </Field>
  )
}
