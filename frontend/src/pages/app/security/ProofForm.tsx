import type { Proof } from '../../../api/twoFactor.ts'
import CodeField from '../../../components/CodeField.tsx'
import FormError from '../../../components/FormError.tsx'
import PasswordField from '../../../components/PasswordField.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import styles from './Security.module.css'

type ProofFormProps = {
  title: string
  explanation: string
  submitLabel: string
  onSubmit: (proof: Proof) => Promise<void>
  onCancel: () => void
}

// Desativar e trocar os códigos de recuperação pedem a senha e um código.
export default function ProofForm({
  title,
  explanation,
  submitLabel,
  onSubmit,
  onCancel,
}: ProofFormProps) {
  const { handleSubmit, error, pending } = useFormSubmit((form) =>
    onSubmit({
      password: String(form.get('password')),
      code: String(form.get('code')),
    }),
  )

  return (
    <form className={styles.step} onSubmit={handleSubmit}>
      <h2>{title}</h2>
      <p>{explanation}</p>
      <PasswordField name="password" autoComplete="current-password" required />
      <CodeField hint="Do aplicativo autenticador, ou um código de recuperação." />
      <FormError message={error} />
      <div className={styles.actions}>
        <button className="button" disabled={pending}>
          {pending ? 'Conferindo…' : submitLabel}
        </button>
        <button
          type="button"
          className="button button-secondary"
          disabled={pending}
          onClick={onCancel}
        >
          Cancelar
        </button>
      </div>
    </form>
  )
}
