import { useState } from 'react'
import { type Memory, MEMORY_MAX_LENGTH } from '../../../api/memory.ts'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import styles from '../plan/PlanForm.module.css'
import patientStyles from './Patient.module.css'

type MemoryFormProps = {
  memory: Memory
  onSave: (text: string) => Promise<void>
}

export default function MemoryForm({ memory, onSave }: MemoryFormProps) {
  const [text, setText] = useState(memory.text)
  const { handleSubmit, error, pending } = useFormSubmit(() => onSave(text))

  return (
    <form className={styles.form} onSubmit={handleSubmit}>
      <textarea
        className={patientStyles.textArea}
        aria-label="Texto"
        rows={10}
        maxLength={MEMORY_MAX_LENGTH}
        value={text}
        onChange={(event) => setText(event.target.value)}
      />
      <p className={patientStyles.soft}>
        {text.length} de {MEMORY_MAX_LENGTH}
      </p>
      <div className={styles.footer}>
        <FormError message={error} />
        <button type="submit" className="button" disabled={pending}>
          Salvar
        </button>
      </div>
    </form>
  )
}
