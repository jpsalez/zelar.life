import { MailX } from 'lucide-react'
import { useEffect, useState, useSyncExternalStore } from 'react'
import { Link, useParams } from 'react-router'
import {
  getCurrentUser,
  getInvite,
  type Invite,
  subscribeSession,
} from '../../api/auth.ts'
import { describeWho } from '../../api/care.ts'
import { errorMessage } from '../../api/http.ts'
import StatusMessage from '../../components/StatusMessage.tsx'
import InviteAnswer from './InviteAnswer.tsx'
import SignUpForm from './SignUpForm.tsx'
import styles from './auth.module.css'

const CLOSED_TITLES: Record<Exclude<Invite['status'], 'pending'>, string> = {
  used: 'Este convite já foi usado',
  expired: 'Este convite venceu',
  canceled: 'Este convite foi cancelado',
  declined: 'Este convite foi recusado',
}

export default function InviteSignUp() {
  const { code = '' } = useParams()
  const user = useSyncExternalStore(subscribeSession, getCurrentUser)
  // undefined enquanto carrega; null quando o convite não existe.
  const [invite, setInvite] = useState<Invite | null>()

  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    getInvite(code).then(setInvite, (caught) => setError(errorMessage(caught)))
  }, [code, attempt, user?.id])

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
      : 'Confira o link ou peça um novo à família.'
    return (
      <>
        <span className={styles.statusIcon}>
          <MailX aria-hidden size={28} />
        </span>
        <div className={styles.heading}>
          <h1>
            {invite ? CLOSED_TITLES[invite.status] : 'Convite não encontrado'}
          </h1>
          <p className={styles.muted}>{askFor}</p>
        </div>
        <Link to={user ? '/assistente' : '/entrar'} className="button">
          {user ? 'Abrir o app' : 'Entrar'}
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
            {describeWho(invite.roles)}
            {invite.roles.includes('responsible') &&
              ', vai organizar o cuidado'}
          </span>
        </p>
      </div>
      <div className={styles.heading}>
        <h1>Cuide de {invite.patientName} com a família</h1>
        {!user && (
          <p className={styles.muted}>Crie sua conta para aceitar o convite.</p>
        )}
      </div>
      {user ? (
        <InviteAnswer code={code} invite={invite} user={user} />
      ) : (
        <>
          <SignUpForm inviteCode={code} />
          <p className={styles.footer}>
            Já tem conta?{' '}
            <Link to={`/entrar?convite=${code}`} className="link">
              Entrar e responder
            </Link>
          </p>
        </>
      )}
    </>
  )
}
