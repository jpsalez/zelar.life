import { useCallback, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import {
  acceptInvite,
  declineInvite,
  type Invite,
  type User,
} from '../../api/auth.ts'
import { getPatientList, loadPatients } from '../../api/care.ts'
import { listMembers } from '../../api/people.ts'
import FormError from '../../components/FormError.tsx'
import StatusMessage from '../../components/StatusMessage.tsx'
import { useAction } from '../../hooks/useAction.ts'
import { useHomePath } from '../../hooks/useHomePath.ts'
import patientStyles from '../app/patient/Patient.module.css'
import { useLoad } from '../app/patient/useLoad.ts'
import SignOutConfirm from '../app/sync/SignOutConfirm.tsx'
import { useSignOut } from '../app/sync/useSignOut.ts'
import styles from './auth.module.css'
import DeclineInvite from './DeclineInvite.tsx'

type InviteAnswerProps = { code: string; invite: Invite; user: User }

// O convite não diz se a conta já está na equipe: é o paciente de mesmo nome
// em que está quem convidou.
async function isInTeam({ patientName, invitedBy }: Invite) {
  await loadPatients()
  const { patients, error } = getPatientList()
  if (!patients) throw new Error(error)
  const teams = await Promise.all(
    patients
      .filter(({ name }) => name === patientName)
      .map(({ id }) => listMembers(id)),
  )
  return teams.flat().some(({ name }) => name === invitedBy)
}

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
  const load = useCallback(
    () => isInTeam(invite).then((inTeam) => ({ inTeam })),
    [invite],
  )
  const { data, failed, reload } = useLoad(load)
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
  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não foi possível conferir o convite."
        onRetry={reload}
      />
    )
  }
  if (!data) return <p className={styles.muted}>Carregando convite…</p>

  return (
    <>
      {data.inTeam ? (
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
