import { useState } from 'react'
import { Link, useNavigate } from 'react-router'
import {
  acceptInvite,
  declineInvite,
  type Invite,
  type User,
} from '../../api/auth.ts'
import FormError from '../../components/FormError.tsx'
import { useAction } from '../../hooks/useAction.ts'
import { useHomePath } from '../../hooks/useHomePath.ts'
import patientStyles from '../app/patient/Patient.module.css'
import SignOutConfirm from '../app/sync/SignOutConfirm.tsx'
import { useSignOut } from '../app/sync/useSignOut.ts'
import styles from './auth.module.css'
import DeclineInvite from './DeclineInvite.tsx'

type InviteAnswerProps = { code: string; invite: Invite; user: User }

// Quem já entrou só precisa aceitar ou recusar.
export default function InviteAnswer({
  code,
  invite,
  user,
}: InviteAnswerProps) {
  const navigate = useNavigate()
  const home = useHomePath()
  const leaving = useSignOut()
  const [declining, setDeclining] = useState(false)
  const [declined, setDeclined] = useState(false)
  const accept = useAction(async () => {
    await acceptInvite(code)
    navigate(home)
  })
  const decline = useAction(async (note: string) => {
    await declineInvite(code, note || undefined)
    setDeclining(false)
    setDeclined(true)
  })

  const openApp = (
    <Link to={home} className="button">
      Abrir o app
    </Link>
  )
  if (declined) {
    return (
      <>
        <p role="status">Convite recusado.</p>
        {openApp}
      </>
    )
  }

  return (
    <>
      {invite.alreadyMember ? (
        <>
          <p role="status">Você já faz parte do cuidado.</p>
          {openApp}
        </>
      ) : (
        <>
          <FormError message={accept.error} />
          <button
            type="button"
            className="button"
            disabled={accept.pending}
            onClick={accept.run}
          >
            Aceitar
          </button>
          <button
            type="button"
            className="button button-secondary"
            disabled={accept.pending}
            onClick={() => setDeclining(true)}
          >
            Recusar
          </button>
        </>
      )}
      <p className={styles.footer}>
        Você está como {user.email}.{' '}
        <button
          type="button"
          className={patientStyles.textButton}
          onClick={leaving.request}
        >
          Não é você? Sair
        </button>
      </p>
      <SignOutConfirm {...leaving.confirm} />
      <DeclineInvite
        open={declining}
        pending={decline.pending}
        error={decline.error}
        onDecline={decline.run}
        onClose={() => {
          decline.reset()
          setDeclining(false)
        }}
      />
    </>
  )
}
