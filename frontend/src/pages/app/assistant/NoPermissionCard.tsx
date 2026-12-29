import { Lock } from 'lucide-react'
import { suggestToResponsible } from '../../../api/assistant.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'
import Outcome from './Outcome.tsx'

type NoPermissionCardProps = {
  messageId: string
  suggestion: string
  resolved?: 'asking' | 'sent' | 'undone'
  onResolve: (value: 'asking' | 'sent' | undefined) => void
}

// Antes de enviar a sugestão ao responsável, pede permissão.
export default function NoPermissionCard({
  messageId,
  suggestion,
  resolved,
  onResolve,
}: NoPermissionCardProps) {
  const { patient } = useAppContext()
  const send = useAction(async () => {
    await suggestToResponsible(patient.id, messageId, suggestion)
    onResolve('sent')
  })

  if (resolved === 'sent') {
    return <Outcome>Enviei a quem organiza o cuidado.</Outcome>
  }

  if (resolved === 'asking') {
    return (
      <section className={styles.card}>
        <h2>Posso enviar sua pergunta a quem organiza o cuidado?</h2>
        <p className={styles.quote}>{suggestion}</p>
        <FormError message={send.error} />
        <div className={styles.actions}>
          <button
            type="button"
            className="button"
            disabled={send.pending}
            onClick={send.run}
          >
            Enviar
          </button>
          <button
            type="button"
            className={'button button-secondary'}
            disabled={send.pending}
            onClick={() => onResolve(undefined)}
          >
            Agora não
          </button>
        </div>
      </section>
    )
  }

  return (
    <section className={styles.card}>
      <h2 className={styles.withIcon}>
        <Lock size={18} aria-hidden />
        Só quem organiza o cuidado pode fazer essa alteração.
      </h2>
      <div className={styles.actions}>
        <button
          type="button"
          className={'button button-secondary'}
          onClick={() => onResolve('asking')}
        >
          Enviar sugestão
        </button>
      </div>
    </section>
  )
}
