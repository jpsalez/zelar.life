import { Mail } from 'lucide-react'
import {
  Link,
  type Location,
  useLocation,
  useNavigate,
  useSearchParams,
} from 'react-router'
import { signIn } from '../../api/auth.ts'
import { useHomePath } from '../../hooks/useHomePath.ts'
import FormError from '../../components/FormError.tsx'
import PasswordField from '../../components/PasswordField.tsx'
import TextField from '../../components/TextField.tsx'
import { useFormSubmit } from '../../hooks/useFormSubmit.ts'
import styles from './auth.module.css'

export default function SignIn() {
  const navigate = useNavigate()
  const home = useHomePath()
  const from: Location | undefined = useLocation().state?.from
  // Quem chegou por um link direto volta para ele.
  const [searchParams] = useSearchParams()
  const inviteCode = searchParams.get('convite')
  // Quem veio de um convite volta a ele, para aceitar ou recusar.
  const destination = inviteCode
    ? `/convite/${inviteCode}`
    : from && from.pathname !== '/'
      ? from
      : home

  const { handleSubmit, error, pending } = useFormSubmit(async (form) => {
    await signIn(String(form.get('email')), String(form.get('password')))
    navigate(destination, { replace: true })
  })

  return (
    <>
      <div className={styles.heading}>
        <h1>Entrar</h1>
        <p className={styles.muted}>
          Veja como está o dia e registre o que aconteceu.
        </p>
      </div>
      <form className={styles.form} onSubmit={handleSubmit}>
        <TextField
          label="E-mail"
          icon={Mail}
          name="email"
          type="email"
          autoComplete="email"
          placeholder="voce@email.com"
          required
        />
        <div className={styles.passwordRow}>
          <PasswordField
            name="password"
            autoComplete="current-password"
            required
          />
          <Link to="/esqueci-a-senha" className={`link ${styles.forgotLink}`}>
            Esqueci a senha
          </Link>
        </div>
        <FormError message={error} />
        <button className="button" disabled={pending}>
          {pending ? 'Entrando…' : 'Entrar'}
        </button>
      </form>
      <p className={styles.divider}>ou</p>
      <Link to="/cadastro" className="button button-secondary">
        Criar uma conta
      </Link>
    </>
  )
}
