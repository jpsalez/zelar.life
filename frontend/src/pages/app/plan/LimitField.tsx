import Field from './Field.tsx'

type LimitFieldProps = {
  label: string
  value: number | undefined
  onChange: (value: number | undefined) => void
}

// Um limite numérico opcional: vazio vira "sem limite".
export default function LimitField({
  label,
  value,
  onChange,
}: LimitFieldProps) {
  return (
    <Field label={label}>
      <input
        type="number"
        inputMode="decimal"
        step="any"
        min={0}
        value={value ?? ''}
        onChange={(event) =>
          onChange(
            event.target.value === '' ? undefined : Number(event.target.value),
          )
        }
      />
    </Field>
  )
}
