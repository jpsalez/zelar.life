import { MessageSquare } from 'lucide-react'
import type { Emergency } from '../../../api/emergency.ts'
import styles from './EmergencyScreen.module.css'
import type { EmergencyState } from './useEmergency.ts'

type EmergencyActionsProps = Pick<EmergencyState, 'respond' | 'close'> & {
  emergency: Emergency
  smsHref?: string // só quando o aviso do app não chegou a ninguém
  onCollapse: () => void
}

// O que dá para fazer, conforme o que o servidor permite a cada um.
export default function EmergencyActions({
  emergency,
  smsHref,
  respond,
  close,
  onCollapse,
}: EmergencyActionsProps) {
  const pending = respond.pending || close.pending

  return (
    <div className={styles.actions}>
      <p role="alert">{respond.error || close.error}</p>
      {smsHref && (
        <a href={smsHref} className="button">
          <MessageSquare size={20} aria-hidden />
          Mandar SMS para a família
        </a>
      )}
      {emergency.canRespond && (
        <>
          <button
            type="button"
            className="button"
            disabled={pending}
            onClick={() => respond.run('coming')}
          >
            Estou indo
          </button>
          <button
            type="button"
            className="button button-secondary"
            disabled={pending}
            onClick={() => respond.run('seen')}
          >
            Só estou vendo
          </button>
        </>
      )}
      <div className={styles.closing}>
        {emergency.canClose && (
          <button
            type="button"
            // Só é a principal quando não há aviso nem resposta a dar.
            className={
              smsHref || emergency.canRespond
                ? 'button button-secondary'
                : 'button'
            }
            disabled={pending}
            onClick={() => close.run('resolved')}
          >
            Já está resolvido
          </button>
        )}
        {emergency.canMarkMistake && (
          <button
            type="button"
            className="button button-secondary"
            disabled={pending}
            onClick={() => close.run('mistake')}
          >
            Foi engano
          </button>
        )}
      </div>
      {(emergency.isMine || emergency.responders.length > 0) && (
        <button
          type="button"
          className="button button-secondary"
          onClick={onCollapse}
        >
          Voltar ao app
        </button>
      )}
    </div>
  )
}
