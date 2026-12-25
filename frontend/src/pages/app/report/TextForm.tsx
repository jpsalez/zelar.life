import { useState } from 'react'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import patientStyles from '../patient/Patient.module.css'
import styles from './Report.module.css'

type TextFormProps = {
  label: string
  initial: string
  maxLength: number
  onSubmit: (text: string) => Promise<void>
}

// Um texto curto: serve à frase e à pergunta ao médico.
export default function TextForm({
  label,
  initial,
  maxLength,
  onSubmit,
}: TextFormProps) {
  const [text, setText] = useState(initial)
  const { handleSubmit, error, pending } = useFormSubmit(() =>
    onSubmit(text.trim()),
  )

  return (
    <form className={styles.sheet} onSubmit={handleSubmit}>
      <textarea
        className={patientStyles.textArea}
        aria-label={label}
        rows={5}
        required
        maxLength={maxLength}
        value={text}
        onChange={(event) => setText(event.target.value)}
      />
      <p className={patientStyles.soft}>
        {text.length} de {maxLength}
      </p>
      <FormError message={error} />
      <button type="submit" className="button" disabled={pending}>
        Salvar
      </button>
    </form>
  )
}
