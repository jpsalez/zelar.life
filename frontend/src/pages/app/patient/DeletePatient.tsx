import { useState } from 'react'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import Field from '../plan/Field.tsx'
import styles from './Patient.module.css'

type DeletePatientProps = {
  name: string
  onDownload: () => void
  onConfirm: (confirmation: string) => Promise<void>
}

export default function DeletePatient({
  name,
  onDownload,
  onConfirm,
}: DeletePatientProps) {
  const [typed, setTyped] = useState('')
  const { handleSubmit, error, pending } = useFormSubmit(() => onConfirm(typed))

  return (
    <form className={styles.detail} onSubmit={handleSubmit}>
      <p>
        Em 7 dias apagamos tudo sobre {name}, inclusive arquivos, para toda a
        equipe. Até lá dá para desfazer.
      </p>
      <button type="button" className={styles.textButton} onClick={onDownload}>
        Baixar os dados antes
      </button>
      <Field label={`Digite ${name} para confirmar`}>
        <input
          value={typed}
          onChange={(event) => setTyped(event.target.value)}
        />
      </Field>
      <FormError message={error} />
      <button
        type="submit"
        className="button"
        disabled={typed.trim() !== name || pending}
      >
        Excluir paciente
      </button>
    </form>
  )
}
