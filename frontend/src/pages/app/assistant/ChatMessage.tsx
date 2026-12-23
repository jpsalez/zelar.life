import { RotateCcw } from 'lucide-react'
import type { Message } from '../../../api/assistant.ts'
import AgentLine from './AgentLine.tsx'
import styles from './Assistant.module.css'
import ChoiceButtons from './ChoiceButtons.tsx'
import ConfirmCard from './ConfirmCard.tsx'
import NoPermissionCard from './NoPermissionCard.tsx'
import RecordCard from './RecordCard.tsx'

type ChatMessageProps = {
  message: Message
  onRetry: () => void
  onResolve: (value: string) => void
  onChoose: (option: string) => void
}

function Card({
  message,
  onResolve,
  onChoose,
}: Omit<ChatMessageProps, 'onRetry'>) {
  const { resolved } = message

  switch (message.kind) {
    case 'confirm':
      return (
        <ConfirmCard
          messageId={message.id}
          change={message.change}
          resolved={resolved}
          onResolve={onResolve}
        />
      )
    case 'choice':
      return (
        <ChoiceButtons
          question={message.question}
          options={message.options}
          chosen={resolved}
          onChoose={onChoose}
        />
      )
    case 'no-permission':
      return (
        <NoPermissionCard
          suggestion={message.suggestion}
          resolved={resolved}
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
        {message.failed && (
          <p className={styles.failed} role="alert">
            <RotateCcw size={14} aria-hidden />
            Não enviada ·{' '}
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
    (message.kind !== 'confirm' || message.resolved === 'confirmed')

  return (
    <div className={styles.answer}>
      <p>{message.text}</p>
      {message.record && <RecordCard record={message.record} />}
      <Card message={message} {...cardProps} />
      {showAction && message.action && <AgentLine action={message.action} />}
    </div>
  )
}
