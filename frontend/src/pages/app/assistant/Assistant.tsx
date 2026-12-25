import { useEffect, useRef, useState } from 'react'
import {
  getConversation,
  keepMessage,
  keptMessage,
  type Message,
  sendMessage,
} from '../../../api/assistant.ts'
import { firstName } from '../../../api/auth.ts'
import type { Role } from '../../../api/care.ts'
import { NetworkError } from '../../../api/errors.ts'
import { errorMessage } from '../../../api/http.ts'
import FormError from '../../../components/FormError.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { isEmergencyText } from '../../../offline/emergencyTerms.ts'
import { dropItems, type OutboxItem } from '../../../offline/outbox.ts'
import {
  useOnline,
  useOutbox,
  useReconnect,
} from '../../../offline/useOffline.ts'
import { toISODate } from '../../../utils/date.ts'
import { newId } from '../../../utils/id.ts'
import { openTasks } from '../records/recordData.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'
import ChatMessage from './ChatMessage.tsx'
import Composer from './Composer.tsx'
import DayDivider from './DayDivider.tsx'
import LateCard from './LateCard.tsx'
import WaitingMessage from './WaitingMessage.tsx'

const SUGGESTIONS: Record<Role, string[]> = {
  caregiver: [
    'O que falta no turno?',
    'Dei a losartana agora',
    'O que aconteceu ontem?',
  ],
  responsible: [
    'Como ela está hoje?',
    'O que aconteceu ontem?',
    'O que falta hoje?',
  ],
  family: [
    'Como ela está hoje?',
    'O que aconteceu ontem?',
    'O que falta hoje?',
  ],
}

function greeting() {
  const hour = new Date().getHours()
  if (hour < 12) return 'Bom dia'
  if (hour < 18) return 'Boa tarde'
  return 'Boa noite'
}

const personMessage = (text: string, choiceOf?: string): Message => ({
  id: newId(),
  from: 'person',
  createdAt: new Date().toISOString(),
  text,
  choiceOf,
})

// A tela Início (6.8): o chat com o assistente.
export default function Assistant() {
  const {
    user,
    patient,
    todayTasks,
    checkEmergency,
    raiseEmergency,
    refreshSummary,
  } = useAppContext()
  const online = useOnline()
  const waiting = useOutbox().items.filter(
    ({ kind, patientId }) =>
      kind === 'assistant_message' && patientId === patient.id,
  )
  const [messages, setMessages] = useState<Message[] | null>(null)
  // Há mensagens mais antigas antes deste cursor.
  const [olderCursor, setOlderCursor] = useState<string | null>(null)
  const [loadError, setLoadError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const [thinking, setThinking] = useState(false)
  const end = useRef<HTMLDivElement>(null)

  useEffect(() => {
    getConversation(patient.id).then(
      (page) => {
        setMessages(page.messages)
        setOlderCursor(page.nextCursor ?? null)
      },
      // Sem internet a conversa não abre, mas dá para escrever.
      (error) =>
        error instanceof NetworkError
          ? setMessages((list) => list ?? [])
          : setLoadError(errorMessage(error)),
    )
  }, [patient.id, attempt])
  useReconnect(() => setAttempt((current) => current + 1))

  // Só mensagem nova (no fim) desce a conversa; as antigas entram no alto.
  const newest = messages?.at(-1)
  useEffect(() => {
    end.current?.scrollIntoView({ behavior: 'smooth', block: 'end' })
  }, [newest, thinking])

  const older = useAction(async () => {
    if (!olderCursor) return
    const page = await getConversation(patient.id, olderCursor)
    setMessages((list) => [...page.messages, ...(list ?? [])])
    setOlderCursor(page.nextCursor ?? null)
  })

  if (loadError) {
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
  if (!messages) {
    return <StatusMessage kind="loading" message="Carregando a conversa…" />
  }

  const append = (message: Message) =>
    setMessages((list) => [...(list ?? []), message])

  const update = (id: string, change: (message: Message) => Message) =>
    setMessages(
      (list) =>
        list?.map((message) =>
          message.id === id ? change(message) : message,
        ) ?? null,
    )

  // `resolved` depende do tipo do cartão, que quem chama conhece.
  const patch = (
    id: string,
    changes: { failure?: string; resolved?: string },
  ) => update(id, (message) => ({ ...message, ...changes }) as Message)

  // Confirmar e desfazer mudam as tarefas de hoje.
  function replace(next: Message) {
    update(next.id, () => next)
    refreshSummary()
  }

  // Sem internet a mensagem fica guardada e não é executada sozinha; os termos
  // graves valem no aparelho, com o id da mensagem (spec 15).
  async function hold(message: Message) {
    if (isEmergencyText(message.text)) {
      raiseEmergency(
        { reason: 'Aviso pelo assistente', source: 'assistant' },
        message.id,
      )
    }
    await keepMessage(patient.id, message)
    setMessages((list) => list?.filter(({ id }) => id !== message.id) ?? null)
  }

  function show(reply: Message) {
    append(reply)
    if (reply.emergency) checkEmergency()
    if (reply.saved) refreshSummary()
  }

  async function ask(message: Message) {
    setThinking(true)
    try {
      show(await sendMessage(patient.id, message))
    } catch (error) {
      const held =
        error instanceof NetworkError &&
        (await hold(message).then(
          () => true,
          () => false,
        ))
      if (held) return
      patch(message.id, { failure: errorMessage(error) })
      // Uma mensagem de emergência dispara mesmo sem resposta.
      checkEmergency()
    } finally {
      setThinking(false)
    }
  }

  function send(text: string, choiceOf?: string) {
    const message = personMessage(text, choiceOf)
    append(message)
    return ask(message)
  }

  // A guardada só sai do aparelho depois de enviada; sem rede, segue guardada.
  async function sendKept(item: OutboxItem) {
    const message = keptMessage(item)
    setThinking(true)
    try {
      const reply = await sendMessage(patient.id, message)
      await dropItems([item])
      append(message)
      show(reply)
    } catch (error) {
      if (error instanceof NetworkError) return
      await dropItems([item])
      append({ ...message, failure: errorMessage(error) })
    } finally {
      setThinking(false)
    }
  }

  function retry(message: Message) {
    patch(message.id, { failure: undefined })
    ask(message)
  }

  function choose(message: Message, option: string) {
    patch(message.id, { resolved: option })
    send(option, message.id)
  }

  const late = openTasks(todayTasks ?? []).find(
    ({ status }) => status === 'late',
  )

  return (
    <div className={styles.chat}>
      <div className={styles.scroller}>
        <div className={styles.thread}>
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
          {messages.length === 0 && (
            <>
              <header className={styles.welcome}>
                <h1>
                  {greeting()}, {firstName(user)}
                  <span className={styles.accent}>.</span>
                </h1>
                <p>Como posso ajudar com {patient.name} hoje?</p>
              </header>

              {late && <LateCard task={late} />}

              <div className={styles.suggestions}>
                {SUGGESTIONS[patient.role].map((suggestion) => (
                  <button
                    key={suggestion}
                    type="button"
                    className={styles.chip}
                    onClick={() => send(suggestion)}
                  >
                    {suggestion}
                  </button>
                ))}
              </div>
            </>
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

          <p className={styles.thinking} role="status">
            {thinking && (
              <>
                <span className={styles.dots} aria-hidden>
                  <i />
                  <i />
                  <i />
                </span>
                Pensando…
              </>
            )}
          </p>
          <div ref={end} />
        </div>
      </div>
      <Composer onSend={send} disabled={thinking} />
    </div>
  )
}
