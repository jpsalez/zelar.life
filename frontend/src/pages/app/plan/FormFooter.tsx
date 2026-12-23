import FormError from '../../../components/FormError.tsx'
import styles from './PlanForm.module.css'

type FormFooterProps = {
  error: string
  preview: string
  submitLabel: string
  pending: boolean
}

// O pé fixo do formulário: o erro, "Como vai ficar" em texto e o botão de salvar.
export default function FormFooter({
  error,
  preview,
  submitLabel,
  pending,
}: FormFooterProps) {
  return (
    <div className={styles.footer}>
      <div className={styles.error}>
        <FormError message={error} />
      </div>
      <div className={styles.preview}>
        <p className="label">Como vai ficar</p>
        <p className={styles.previewText}>{preview}</p>
      </div>
      <button type="submit" className="button" disabled={pending}>
        {submitLabel}
      </button>
    </div>
  )
}
