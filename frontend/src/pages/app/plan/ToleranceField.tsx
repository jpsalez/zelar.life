import Field from './Field.tsx'

const MINUTES = [15, 30, 60, 90, 120]

type ToleranceFieldProps = {
  value: number
  onChange: (minutes: number) => void
}

export default function ToleranceField({
  value,
  onChange,
}: ToleranceFieldProps) {
  return (
    <Field label="Considerar atrasada depois de" select>
      <select
        value={value}
        onChange={(event) => onChange(Number(event.target.value))}
      >
        {MINUTES.map((minutes) => (
          <option key={minutes} value={minutes}>
            {minutes} minutos
          </option>
        ))}
      </select>
    </Field>
  )
}
