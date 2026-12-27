import { useEffect, useRef, useState } from 'react'
import { getConversation, type Message } from '../../../api/assistant.ts'
import { firstName } from '../../../api/auth.ts'
import { NetworkError } from '../../../api/errors.ts'
import { errorMessage } from '../../../api/http.ts'
import FormError from '../../../components/FormError.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { dropItems } from '../../../offline/outbox.ts'
import { useOnline, useReconnect } from '../../../offline/useOffline.ts'
import { toISODate } from '../../../utils/date.ts'
import { greeting } from '../../../utils/greeting.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'
import ChatMessage from './ChatMessage.tsx'
import Composer from './Composer.tsx'
import DayDivider from './DayDivider.tsx'
import Suggestions from './Suggestions.tsx'
import Thinking from './Thinking.tsx'
import { useConversation } from './useConversation.ts'
import WaitingMessage from './WaitingMessage.tsx'

// O que o servidor ainda não lista continua no fim: o escrito enquanto a
// conversa carregava, o em andamento e o que falhou.
function withUnlisted(page: Message[], current: Message[]) {
  const listed = new Set(page.map(({ id }) => id))
  const oldest = page[0]?.createdAt ?? ''
  return [
    ...page,
    ...current.filter(
      ({ id, createdAt, failure }) =>
        !listed.has(id) && (createdAt > oldest || failure),
    ),
  ]
}

// A tela inicial: a conversa com o assistente.
export default function Assistant() {
  const { user, patient } = useAppContext()
  const online = useOnline()
  const {
    messages,
    setMessages,
    thinking,
    waiting,
    send,
    sendKept,
    retry,
    patch,
    replace,
    choose,
  } = useConversation()
  const [loaded, setLoaded] = useState(false)
  // Há mensagens mais antigas antes deste cursor.
  const [olderCursor, setOlderCursor] = useState<string | null>(null)
  const [loadError, setLoadError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const end = useRef<HTMLDivElement>(null)

  useEffect(() => {
    getConversation(patient.id).then(
      (page) => {
        setMessages((list) => withUnlisted(page.messages, list))
        setLoaded(true)
        setLoadError('')
        setOlderCursor(page.nextCursor ?? null)
      },
      // Sem internet a conversa não abre, mas dá para escrever.
      (error) =>
        error instanceof NetworkError
          ? setLoaded(true)
          : setLoadError(errorMessage(error)),
    )
  }, [patient.id, attempt, setMessages])
  useReconnect(() => setAttempt((current) => current + 1))

  // Só mensagem nova (no fim) desce a conversa; as antigas entram no alto.
  const newest = messages.at(-1)
  useEffect(() => {
    end.current?.scrollIntoView({ behavior: 'smooth', block: 'end' })
  }, [newest, thinking])

  const older = useAction(async () => {
    if (!olderCursor) return
    const page = await getConversation(patient.id, olderCursor)
    setMessages((list) => [...page.messages, ...list])
    setOlderCursor(page.nextCursor ?? null)
  })

  if (loadError && !loaded) {
    return (
      <StatusMessage
        kind="error"
        message={loadError}
        onRetry={() => {
          setLoadError('')
          setAttempt((current) => current + 1)
        }}
      />
    )
  }
  if (!loaded) {
    return <StatusMessage kind="loading" message="Carregando a conversa…" />
  }

  const isEmpty = messages.length === 0 && waiting.length === 0

  return (
    <div className={`${styles.chat} ${isEmpty ? styles.empty : ''}`}>
      <div className={styles.scroller}>
        <div className={styles.thread}>
          <FormError message={loadError} />
          {olderCursor !== null && (
            <>
              <button
                type="button"
                className={`link ${styles.textButton}`}
                disabled={older.pending}
                onClick={older.run}
              >
                Ver mais
              </button>
              <FormError message={older.error} />
            </>
          )}
          {isEmpty && (
            <header className={styles.welcome}>
              <h1>
                {greeting()}, {firstName(user)}.
              </h1>
              <p>Como posso ajudar com {patient.name} hoje?</p>
            </header>
          )}

          {messages.map((message, index) => {
            const date = toISODate(new Date(message.createdAt))
            const newDay =
              index === 0 ||
              date !== toISODate(new Date(messages[index - 1].createdAt))
            return (
              <div key={message.id} className={styles.entry}>
                {newDay && <DayDivider date={date} />}
                <ChatMessage
                  message={message}
                  onRetry={() => retry(message)}
                  onResolve={(resolved) => patch(message.id, { resolved })}
                  onReplace={replace}
                  onChoose={(option) => choose(message, option)}
                />
              </div>
            )
          })}

          {waiting.map((item) => (
            <WaitingMessage
              key={item.id}
              item={item}
              online={online}
              onSend={() => sendKept(item)}
              onDiscard={() => void dropItems([item])}
            />
          ))}

          <Thinking active={thinking} />
          <div ref={end} />
        </div>
      </div>
      <Composer onSend={send} disabled={thinking} />
      {isEmpty && <Suggestions onChoose={send} />}
    </div>
  )
}
