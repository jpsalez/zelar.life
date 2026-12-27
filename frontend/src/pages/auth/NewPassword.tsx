import { LinkIcon } from 'lucide-react'
import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { resetPassword } from '../../api/auth.ts'
import { hasCode } from '../../api/http.ts'
import FormError from '../../components/FormError.tsx'
import PasswordField from '../../components/PasswordField.tsx'
import { useFormSubmit } from '../../hooks/useFormSubmit.ts'
import styles from './auth.module.css'
import { takeToken } from './takeToken.ts'

// A chegada pelo link do "Esqueci a senha".
export default function NewPassword() {
  const [token] = useState(takeToken)
  const [expired, setExpired] = useState(!token)
  const navigate = useNavigate()

  const { handleSubmit, error, pending } = useFormSubmit(async (form) => {
    try {
      await resetPassword(token, String(form.get('password')))
    } catch (caught) {
      if (!hasCode(caught, 'reset_invalid')) throw caught
      setExpired(true)
      return
    }
    navigate('/entrar', { replace: true, state: { passwordChanged: true } })
  })

  if (expired) {
    return (
      <>
        <span className={styles.statusIcon}>
          <LinkIcon aria-hidden size={28} />
        </span>
        <div className={styles.heading}>
          <h1>Este link não vale mais</h1>
          <p className={styles.muted} role="alert">
            Ele vale por 1 hora e só pode ser usado uma vez. Peça outro.
          </p>
        </div>
        <Link to="/esqueci-a-senha" className="button">
          Pedir outro link
        </Link>
      </>
    )
  }

  return (
    <>
      <div className={styles.heading}>
        <h1>Criar uma nova senha</h1>
        <p className={styles.muted}>Use pelo menos 8 caracteres.</p>
      </div>
      <form className={styles.form} onSubmit={handleSubmit}>
        <PasswordField
          name="password"
          autoComplete="new-password"
          minLength={8}
          maxLength={128}
          required
        />
        <FormError message={error} />
        <button className="button" disabled={pending}>
          {pending ? 'Salvando…' : 'Salvar a senha'}
        </button>
      </form>
    </>
  )
}
