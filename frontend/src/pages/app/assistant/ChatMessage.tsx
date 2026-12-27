import { RotateCcw } from 'lucide-react'
import type { Message } from '../../../api/assistant.ts'
import AgentLine from './AgentLine.tsx'
import styles from './Assistant.module.css'
import ChoiceButtons from './ChoiceButtons.tsx'
import ConfirmCard from './ConfirmCard.tsx'
import NoPermissionCard from './NoPermissionCard.tsx'
import RecordCard from './RecordCard.tsx'
import ReplyText from './ReplyText.tsx'

type ChatMessageProps = {
  message: Message
  onRetry: () => void
  onResolve: (value: 'asking' | 'sent' | undefined) => void
  onReplace: (message: Message) => void
  onChoose: (option: string) => void
}

function Card({
  message,
  onResolve,
  onReplace,
  onChoose,
}: Omit<ChatMessageProps, 'onRetry'>) {
  switch (message.kind) {
    case 'confirm':
    case 'rewrite':
      return <ConfirmCard message={message} onReplace={onReplace} />
    case 'choice':
      return (
        <ChoiceButtons
          question={message.question}
          options={message.options}
          chosen={message.resolved}
          onChoose={onChoose}
        />
      )
    case 'no-permission':
      return (
        <NoPermissionCard
          messageId={message.id}
          suggestion={message.suggestion}
          resolved={message.resolved}
          onResolve={onResolve}
        />
      )
    default:
      return null
  }
}

export default function ChatMessage({
  message,
  onRetry,
  ...cardProps
}: ChatMessageProps) {
  if (message.from === 'person') {
    return (
      <div className={styles.personMessage}>
        <p className={styles.bubble}>{message.text}</p>
        {message.failure && (
          <p className={styles.failed} role="alert">
            <RotateCcw size={14} aria-hidden />
            {message.failure} ·{' '}
            <button
              type="button"
              className={`link ${styles.textButton}`}
              onClick={onRetry}
            >
              Tentar de novo
            </button>
          </p>
        )}
      </div>
    )
  }

  // A linha do agente de uma alteração só aparece depois de salva.
  const showAction =
    message.action &&
    ((message.kind !== 'confirm' && message.kind !== 'rewrite') ||
      message.resolved === 'confirmed' ||
      message.resolved === 'sent')

  return (
    <div className={styles.answer}>
      <ReplyText text={message.text} />
      {message.saved && (
        <RecordCard message={message} onReplace={cardProps.onReplace} />
      )}
      <Card message={message} {...cardProps} />
      {showAction && message.action && <AgentLine action={message.action} />}
    </div>
  )
}
