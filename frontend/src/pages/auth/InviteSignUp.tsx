import { MailX } from 'lucide-react'
import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { getInvite, type Invite } from '../../api/auth.ts'
import { ROLE_LABELS } from '../../api/care.ts'
import { errorMessage } from '../../api/http.ts'
import StatusMessage from '../../components/StatusMessage.tsx'
import SignUpForm from './SignUpForm.tsx'
import styles from './auth.module.css'

export default function InviteSignUp() {
  const { code = '' } = useParams()
  // undefined enquanto carrega; null quando o convite não existe.
  const [invite, setInvite] = useState<Invite | null>()

  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    getInvite(code).then(setInvite, (caught) => setError(errorMessage(caught)))
  }, [code, attempt])

  if (error) {
    return (
      <StatusMessage
        kind="error"
        message={error}
        onRetry={() => {
          setError('')
          setAttempt((current) => current + 1)
        }}
      />
    )
  }

  if (invite === undefined) {
    return <p className={styles.muted}>Carregando convite…</p>
  }

  if (invite?.status !== 'pending') {
    const askFor = invite
      ? `Peça um novo para ${invite.invitedBy}.`
      : 'Peça um novo à família.'
    return (
      <>
        <span className={styles.statusIcon}>
          <MailX aria-hidden size={28} />
        </span>
        <div className={styles.heading}>
          <h1>Este convite não vale mais</h1>
          <p className={styles.muted}>{askFor}</p>
        </div>
        <Link to="/entrar" className="button">
          Entrar
        </Link>
      </>
    )
  }

  return (
    <>
      <div className={styles.invite}>
        <span className={styles.avatar} aria-hidden>
          {invite.invitedBy[0]}
        </span>
        <p>
          <strong>{invite.invitedBy}</strong> convidou você para o Zelar
          <br />
          <span className={styles.role}>
            {invite.roles.map((role) => ROLE_LABELS[role]).join(' e ')}
          </span>
        </p>
      </div>
      <div className={styles.heading}>
        <h1>Cuide de {invite.patientName} com a família</h1>
        <p className={styles.muted}>Crie sua conta para aceitar o convite.</p>
      </div>
      <SignUpForm inviteCode={code} />
      <p className={styles.footer}>
        Já tem conta?{' '}
        <Link to={`/entrar?convite=${code}`} className="link">
          Entrar e aceitar
        </Link>
      </p>
    </>
  )
}
