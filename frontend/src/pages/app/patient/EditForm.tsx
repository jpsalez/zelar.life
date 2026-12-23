import { useState } from 'react'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import Field from '../plan/Field.tsx'
import styles from '../plan/PlanForm.module.css'

export type EditField = {
  name: string
  label: string
  value: string
  type?: 'date' | 'tel' | 'time'
  options?: { value: string; label: string }[]
  required?: string // a mensagem quando fica em branco
  placeholder?: string
}

type EditFormProps = {
  fields: EditField[]
  submitLabel?: string
  onSubmit: (values: Record<string, string>) => Promise<void>
}

// Um formulário de poucos campos: serve aos blocos da ficha, aos contatos e ao
// primeiro passo do cadastro.
export default function EditForm({
  fields,
  submitLabel = 'Salvar',
  onSubmit,
}: EditFormProps) {
  const [values, setValues] = useState(() =>
    Object.fromEntries(fields.map(({ name, value }) => [name, value])),
  )
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const missing = fields.find(
      ({ name, required }) => required && !values[name].trim(),
    )
    if (missing) throw new Error(missing.required)
    await onSubmit(values)
  })

  return (
    <form className={styles.form} onSubmit={handleSubmit} noValidate>
      <div className={styles.fields}>
        {fields.map(({ name, label, type, options, placeholder }) => {
          const props = {
            value: values[name],
            onChange: (event: { target: { value: string } }) =>
              setValues({ ...values, [name]: event.target.value }),
          }
          return (
            <Field key={name} label={label} select={Boolean(options)}>
              {options ? (
                <select {...props}>
                  {options.map((option) => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </select>
              ) : (
                <input type={type} placeholder={placeholder} {...props} />
              )}
            </Field>
          )
        })}
      </div>
      <div className={styles.footer}>
        <FormError message={error} />
        <button type="submit" className="button" disabled={pending}>
          {submitLabel}
        </button>
      </div>
    </form>
  )
}
