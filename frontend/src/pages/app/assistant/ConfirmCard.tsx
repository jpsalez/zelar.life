import { Link } from 'react-router'
import { cancelChange, confirmChange } from '../../../api/assistant.ts'
import type { Message } from '../../../api/assistant.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'
import InvitationLink from './InvitationLink.tsx'
import Outcome from './Outcome.tsx'

type CardMessage = Extract<Message, { kind: 'confirm' | 'rewrite' }>

const OUTCOMES: Record<NonNullable<CardMessage['resolved']>, string> = {
  confirmed: 'Alteração salva.',
  sent: 'Mensagem enviada.',
  cancelled: 'Alteração cancelada.',
  undone: 'Alteração desfeita.',
}

type ConfirmCardProps = {
  message: CardMessage
  onReplace: (message: Message) => void
}

// Nada é salvo antes do toque em Confirmar.
export default function ConfirmCard({ message, onReplace }: ConfirmCardProps) {
  const { patient } = useAppContext()
  const { id, change, resolved, invitationCode, invitationEmailed, reportId } =
    message
  const answer = useAction(async (send: typeof confirmChange) => {
    onReplace(await send(patient.id, id))
  })

  if (resolved === 'confirmed' && reportId) {
    return (
      <>
        <Outcome>Relatório gerado.</Outcome>
        <Link to={`/relatorio/${reportId}`} className="link">
          Abrir relatório
        </Link>
      </>
    )
  }

  if (resolved) {
    return (
      <>
        <Outcome>{OUTCOMES[resolved]}</Outcome>
        {invitationCode && (
          <InvitationLink code={invitationCode} emailed={invitationEmailed} />
        )}
      </>
    )
  }

  return (
    <section className={styles.card} aria-labelledby={`${id}-title`}>
      <h2 id={`${id}-title`}>Confirmar alteração</h2>
      {message.kind === 'rewrite' && (
        <>
          <p className="label">Você escreveu</p>
          <p className={styles.quote}>{message.original}</p>
          <p className="label">Vai ficar registrado</p>
          <p className={styles.quote}>{message.rewritten}</p>
        </>
      )}
      {change && (
        <div className={styles.diff}>
          <p>
            <span className="label">Antes</span>
            {change.title}
            <small>{change.before}</small>
          </p>
          <p>
            <span className="label">Depois</span>
            {change.title}
            <small>{change.after}</small>
          </p>
        </div>
      )}
      <FormError message={answer.error} />
      <div className={styles.actions}>
        <button
          type="button"
          className="button"
          disabled={answer.pending}
          onClick={() => answer.run(confirmChange)}
        >
          Confirmar
        </button>
        <button
          type="button"
          className="button button-secondary"
          disabled={answer.pending}
          onClick={() => answer.run(cancelChange)}
        >
          Cancelar
        </button>
      </div>
    </section>
  )
}
