import { signInWithCode } from '../../api/auth.ts'
import { errorMessage, hasCode } from '../../api/http.ts'
import CodeField from '../../components/CodeField.tsx'
import FormError from '../../components/FormError.tsx'
import { useFormSubmit } from '../../hooks/useFormSubmit.ts'
import patientStyles from '../app/patient/Patient.module.css'
import styles from './auth.module.css'

type SignInCodeProps = {
  challenge: string
  onSignedIn: () => void
  onBack: (reason?: string) => void // volta à senha, com o motivo se o prazo acabou
}

// O segundo passo de entrar, para a conta com verificação em duas etapas.
export default function SignInCode({
  challenge,
  onSignedIn,
  onBack,
}: SignInCodeProps) {
  const { handleSubmit, error, pending } = useFormSubmit(async (form) => {
    try {
      await signInWithCode(challenge, String(form.get('code')))
    } catch (caught) {
      if (!hasCode(caught, 'two_factor_expired')) throw caught
      return onBack(errorMessage(caught))
    }
    onSignedIn()
  })

  return (
    <>
      <div className={styles.heading}>
        <h1>Código de verificação</h1>
        <p className={styles.muted}>
          Abra o aplicativo autenticador e digite o código de 6 dígitos.
        </p>
      </div>
      <form className={styles.form} onSubmit={handleSubmit}>
        <CodeField
          hint="Sem o celular? Digite um dos seus códigos de recuperação."
          autoFocus
        />
        <FormError message={error} />
        <button className="button" disabled={pending}>
          {pending ? 'Conferindo…' : 'Confirmar'}
        </button>
      </form>
      <button
        type="button"
        className={patientStyles.textButton}
        onClick={() => onBack()}
      >
        Voltar
      </button>
    </>
  )
}
