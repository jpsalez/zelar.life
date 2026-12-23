import { useState } from 'react'
import type { Invitation } from '../../../api/people.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { describeRoles, formatDay } from './format.ts'
import styles from './Patient.module.css'

type InvitationRowProps = {
  invitation: Invitation
  onResend: () => Promise<void>
  onCancel: () => Promise<void>
}

export default function InvitationRow({
  invitation,
  onResend,
  onCancel,
}: InvitationRowProps) {
  const [confirming, setConfirming] = useState(false)
  const resend = useAction(onResend)
  const cancel = useAction(onCancel)
  const { name, relation, roles, expiresAt, expired } = invitation

  return (
    <li className={styles.invitation}>
      <div className={styles.personText}>
        <strong>{name}</strong>
        <span>
          {relation} · {describeRoles(roles)}
        </span>
        <span>
          {expired ? 'Venceu em' : 'Vale até'} {formatDay(expiresAt)}
        </span>
      </div>
      <div className={styles.rowActions}>
        {confirming ? (
          <>
            <button
              type="button"
              className={styles.textButton}
              disabled={cancel.pending}
              onClick={cancel.run}
            >
              Sim, cancelar o convite
            </button>
            <button
              type="button"
              className={styles.textButton}
              onClick={() => setConfirming(false)}
            >
              Voltar
            </button>
          </>
        ) : (
          <>
            <button
              type="button"
              className={styles.textButton}
              aria-label={`Reenviar o convite de ${name}`}
              disabled={resend.pending}
              onClick={resend.run}
            >
              Reenviar
            </button>
            <button
              type="button"
              className={styles.textButton}
              aria-label={`Cancelar o convite de ${name}`}
              onClick={() => setConfirming(true)}
            >
              Cancelar
            </button>
          </>
        )}
      </div>
      <FormError message={resend.error || cancel.error} />
    </li>
  )
}
