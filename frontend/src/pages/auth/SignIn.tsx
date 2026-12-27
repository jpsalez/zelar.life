import { Mail } from 'lucide-react'
import { useState } from 'react'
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
import InlineNotice from '../../components/InlineNotice.tsx'
import PasswordField from '../../components/PasswordField.tsx'
import TextField from '../../components/TextField.tsx'
import { useFormSubmit } from '../../hooks/useFormSubmit.ts'
import styles from './auth.module.css'
import SignInCode from './SignInCode.tsx'

export default function SignIn() {
  const navigate = useNavigate()
  const home = useHomePath()
  const { state } = useLocation()
  const from: Location | undefined = state?.from
  // Quem chegou por um link direto volta para ele.
  const [searchParams] = useSearchParams()
  const inviteCode = searchParams.get('convite')
  // Quem veio de um convite volta a ele, para aceitar ou recusar.
  const destination = inviteCode
    ? `/convite/${inviteCode}`
    : from && from.pathname !== '/'
      ? from
      : home

  const enter = () => navigate(destination, { replace: true })
  // A senha certa de quem tem verificação em duas etapas: falta o código.
  const [challenge, setChallenge] = useState<string | null>(null)
  const [expired, setExpired] = useState('')

  const { handleSubmit, error, pending } = useFormSubmit(async (form) => {
    setExpired('')
    const pendingCode = await signIn(
      String(form.get('email')),
      String(form.get('password')),
    )
    if (pendingCode) setChallenge(pendingCode)
    else enter()
  })

  if (challenge) {
    return (
      <SignInCode
        challenge={challenge}
        onSignedIn={enter}
        onBack={(reason = '') => {
          setChallenge(null)
          setExpired(reason)
        }}
      />
    )
  }

  return (
    <>
      <div className={styles.heading}>
        <h1>Entrar</h1>
        <p className={styles.muted}>
          Veja como está o dia e registre o que aconteceu.
        </p>
      </div>
      <InlineNotice
        message={
          state?.passwordChanged ? 'Sua senha mudou. Entre com a nova.' : ''
        }
      />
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
        <FormError message={error || expired} />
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
