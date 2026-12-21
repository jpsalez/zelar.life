import type { Reply } from '../../../api/care.ts'
import LogoMark from '../../../components/LogoMark.tsx'
import styles from './Assistant.module.css'
import RecordCard from './RecordCard.tsx'

export type Message = Reply & {
  id: string
  from: 'person' | 'assistant'
  failed?: boolean
}

type ChatMessageProps = { message: Message; onRetry: () => void }

export default function ChatMessage({ message, onRetry }: ChatMessageProps) {
  if (message.from === 'person') {
    return (
      <div className={styles.personMessage}>
        <p className={styles.bubble}>{message.text}</p>
        {message.failed && (
          <p className={styles.failed}>
            Não enviada ·{' '}
            <button type="button" className="link" onClick={onRetry}>
              Tentar de novo
            </button>
          </p>
        )}
      </div>
    )
  }

  return (
    <div className={styles.assistantMessage}>
      <LogoMark className={styles.avatar} />
      <div className={styles.answer}>
        <p>{message.text}</p>
        {message.record && <RecordCard record={message.record} />}
      </div>
    </div>
  )
}
