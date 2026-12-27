import { Clock } from 'lucide-react'
import type { OutboxItem } from '../../../offline/outbox.ts'
import { formatClock } from '../../../utils/date.ts'
import styles from './Assistant.module.css'

type WaitingMessageProps = {
  item: OutboxItem
  online: boolean
  onSend: () => void
  onDiscard: () => void
}

// A mensagem escrita sem internet: fica guardada e só vai se a pessoa
// confirmar depois (spec 15).
export default function WaitingMessage({
  item,
  online,
  onSend,
  onDiscard,
}: WaitingMessageProps) {
  return (
    <div className={styles.personMessage}>
      <p className={styles.bubble}>{item.title}</p>
      {online ? (
        <p className={styles.failed} role="status">
          Você escreveu às {formatClock(new Date(item.occurredAt))}. Ainda é
          para enviar?
          <button
            type="button"
            className={`link ${styles.textButton}`}
            onClick={onSend}
          >
            Enviar
          </button>
          <button
            type="button"
            className={`link ${styles.textButton}`}
            onClick={onDiscard}
          >
            Descartar
          </button>
        </p>
      ) : (
        <p className={styles.failed} role="status">
          <Clock size={14} aria-hidden />
          Sem internet. Para registrar agora, use a tela Tarefas.
        </p>
      )}
    </div>
  )
}
