import { useState } from 'react'
import { initials } from '../../../utils/initials.ts'
import type { Invitation } from '../../../api/people.ts'
import Avatar from '../../../components/Avatar.tsx'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import styles from './Care.module.css'
import { formatDay } from './format.ts'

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
    <div className={`card ${styles.invitation}`}>
      <div className={styles.person}>
        <Avatar label={initials(name)} className={styles.invited} />
        <div className={styles.text}>
          <strong>{name}</strong>
          <span>
            {relation}
            {roles.includes('responsible') && ', vai organizar o cuidado'}
          </span>
          <span>
            {expired ? 'Convite venceu em' : 'Convite sem resposta, até'}{' '}
            {formatDay(expiresAt)}
          </span>
        </div>
      </div>
      <div className={styles.invitationActions}>
        {confirming ? (
          <>
            <button
              type="button"
              className="text-action"
              disabled={cancel.pending}
              onClick={cancel.run}
            >
              Sim, cancelar o convite
            </button>
            <button
              type="button"
              className="text-action"
              onClick={() => setConfirming(false)}
            >
              Voltar
            </button>
          </>
        ) : (
          <>
            <button
              type="button"
              className="text-action"
              aria-label={`Reenviar o convite de ${name}`}
              disabled={resend.pending}
              onClick={resend.run}
            >
              Reenviar convite
            </button>
            <button
              type="button"
              className="text-action"
              aria-label={`Cancelar o convite de ${name}`}
              onClick={() => setConfirming(true)}
            >
              Cancelar
            </button>
          </>
        )}
      </div>
      <FormError message={resend.error || cancel.error} />
    </div>
  )
}
