import { Mail, MailCheck } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import { requestPasswordReset } from '../../api/auth.ts'
import FormError from '../../components/FormError.tsx'
import TextField from '../../components/TextField.tsx'
import { useFormSubmit } from '../../hooks/useFormSubmit.ts'
import styles from './auth.module.css'

export default function ForgotPassword() {
  const [sent, setSent] = useState(false)

  const { handleSubmit, error, pending } = useFormSubmit(async (form) => {
    await requestPasswordReset(String(form.get('email')))
    setSent(true)
  })

  const backToSignIn = (
    <Link to="/entrar" className="button button-secondary">
      Voltar para entrar
    </Link>
  )

  if (sent) {
    return (
      <>
        <span className={styles.statusIcon}>
          <MailCheck aria-hidden size={28} />
        </span>
        <div className={styles.heading}>
          <h1>Confira seu e-mail</h1>
          <p className={styles.muted}>
            Se houver uma conta com esse e-mail, enviamos um link para criar uma
            nova senha. O link vale por 1 hora.
          </p>
        </div>
        {backToSignIn}
      </>
    )
  }

  return (
    <>
      <div className={styles.heading}>
        <h1>Esqueci a senha</h1>
        <p className={styles.muted}>
          Digite seu e-mail e enviaremos um link para criar uma nova senha.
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
        <FormError message={error} />
        <button className="button" disabled={pending}>
          {pending ? 'Enviando…' : 'Enviar link'}
        </button>
      </form>
      {backToSignIn}
    </>
  )
}
