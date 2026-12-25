import { MailCheck } from 'lucide-react'
import { useEffect, useState, useSyncExternalStore } from 'react'
import {
  getCurrentUser,
  resendConfirmation,
  type User,
} from '../../api/auth.ts'
import {
  getPatientList,
  loadPatients,
  subscribePatients,
} from '../../api/care.ts'
import { setEmailHeld } from '../../api/emailGate.ts'
import { api } from '../../api/http.ts'
import FormError from '../../components/FormError.tsx'
import InlineNotice from '../../components/InlineNotice.tsx'
import { useAction } from '../../hooks/useAction.ts'
import HeldEmergency from '../app/emergency/HeldEmergency.tsx'
import patientStyles from '../app/patient/Patient.module.css'
import SignOutConfirm from '../app/sync/SignOutConfirm.tsx'
import { useSignOut } from '../app/sync/useSignOut.ts'
import styles from './auth.module.css'

const NOT_YET = 'Ainda não confirmado. Abra o link que enviamos ao seu e-mail.'

// O servidor exige o e-mail confirmado e o desta conta ainda não foi: nada do
// app abre até lá. Confirmado, a pessoa segue de onde estava.
export default function UnconfirmedEmail() {
  const user = getCurrentUser()
  // A emergência não espera a confirmação: quem já cuida de alguém a alcança.
  const { patients } = useSyncExternalStore(subscribePatients, getPatientList)
  useEffect(() => void loadPatients(), [])
  const leaving = useSignOut()
  const [resent, setResent] = useState(false)
  const recheck = useAction(async () => {
    const { emailConfirmed } = await api<User>('/auth/me')
    if (!emailConfirmed) throw new Error(NOT_YET)
    setEmailHeld(false)
  })
  const resend = useAction(async () => {
    setResent(false)
    await resendConfirmation()
    setResent(true)
  })
  const busy = recheck.pending || resend.pending

  return (
    <>
      <span className={styles.statusIcon}>
        <MailCheck aria-hidden size={28} />
      </span>
      <div className={styles.heading}>
        <h1>Confirme seu e-mail</h1>
        <p className={styles.muted}>
          Enviamos um link para {user?.email}. Abra-o para continuar.
        </p>
      </div>
      <FormError message={recheck.error || resend.error} />
      <InlineNotice
        done
        message={
          resent ? 'Reenviamos, se o último saiu há mais de 1 minuto.' : ''
        }
      />
      <button
        type="button"
        className="button"
        disabled={busy}
        onClick={recheck.run}
      >
        {recheck.pending ? 'Conferindo…' : 'Já confirmei'}
      </button>
      <button
        type="button"
        className="button button-secondary"
        disabled={busy}
        onClick={resend.run}
      >
        {resend.pending ? 'Enviando…' : 'Reenviar e-mail'}
      </button>
      <button
        type="button"
        className={patientStyles.textButton}
        onClick={leaving.request}
      >
        Sair
      </button>
      {user &&
        patients?.map((patient) => (
          <HeldEmergency key={patient.id} patient={patient} user={user} />
        ))}
      <SignOutConfirm {...leaving.confirm} />
    </>
  )
}
