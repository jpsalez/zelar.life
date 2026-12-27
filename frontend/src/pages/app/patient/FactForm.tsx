import { useState } from 'react'
import { FACT_MAX_LENGTH } from '../../../api/facts.ts'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import Field from '../plan/Field.tsx'
import styles from '../plan/PlanForm.module.css'
import patientStyles from './Patient.module.css'

type FactFormProps = {
  text: string // vazio ao adicionar
  patientName: string
  onSave: (text: string) => Promise<void>
}

export default function FactForm({
  text: saved,
  patientName,
  onSave,
}: FactFormProps) {
  const [text, setText] = useState(saved)
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    if (!text.trim()) throw new Error('Escreva o que o Zelar deve saber.')
    await onSave(text.trim())
  })

  return (
    <form className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        <Field label={`Sobre ${patientName}`}>
          <textarea
            className={patientStyles.textArea}
            rows={4}
            maxLength={FACT_MAX_LENGTH}
            value={text}
            onChange={(event) => setText(event.target.value)}
          />
        </Field>
        <p className={patientStyles.soft}>
          A equipe de {patientName} vê isto. Remédio e dose ficam no Plano.
        </p>
      </div>
      <div className={styles.footer}>
        <FormError message={error} />
        <button type="submit" className="button" disabled={pending}>
          Salvar
        </button>
      </div>
    </form>
  )
}
