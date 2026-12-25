import { MailCheck, MailX } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { confirmEmail } from '../../api/auth.ts'
import { setEmailHeld } from '../../api/emailGate.ts'
import { errorMessage } from '../../api/http.ts'
import styles from './auth.module.css'

// O link do e-mail traz o código depois do "#", que não vai ao servidor nem ao
// histórico de quem hospeda: é lido uma vez e sai do endereço.
function takeToken() {
  const token = new URLSearchParams(location.hash.slice(1)).get('token') ?? ''
  history.replaceState(history.state, '', location.pathname)
  return token
}

// A chegada pelo link de confirmação de e-mail.
export default function ConfirmEmail() {
  const [token] = useState(takeToken)
  // undefined enquanto confere; '' quando deu certo.
  const [failure, setFailure] = useState<string>()

  useEffect(() => {
    confirmEmail(token).then(
      () => {
        setEmailHeld(false)
        setFailure('')
      },
      (caught) => setFailure(errorMessage(caught)),
    )
  }, [token])

  if (failure === undefined) {
    return <p className={styles.muted}>Confirmando seu e-mail…</p>
  }

  const Icon = failure ? MailX : MailCheck
  return (
    <>
      <span className={styles.statusIcon}>
        <Icon aria-hidden size={28} />
      </span>
      <div className={styles.heading}>
        <h1>{failure ? 'Não deu para confirmar' : 'E-mail confirmado'}</h1>
        <p className={styles.muted} role={failure ? 'alert' : 'status'}>
          {failure || 'Tudo certo. Você já pode usar o Zelar.'}
        </p>
      </div>
      <Link to="/" className="button">
        Abrir o app
      </Link>
    </>
  )
}
