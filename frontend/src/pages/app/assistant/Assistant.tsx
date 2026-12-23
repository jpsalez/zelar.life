import { useEffect, useRef, useState } from 'react'
import {
  getConversation,
  type Message,
  type Reply,
  saveConversation,
  sendMessage,
} from '../../../api/assistant.ts'
import { firstName } from '../../../api/auth.ts'
import type { Role } from '../../../api/care.ts'
import { toISODate } from '../../../utils/date.ts'
import { openTasks } from '../records/recordData.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'
import ChatMessage from './ChatMessage.tsx'
import Composer from './Composer.tsx'
import DayDivider from './DayDivider.tsx'
import LateCard from './LateCard.tsx'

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

const assistantMessage = (reply: Reply): Message => ({
  id: crypto.randomUUID(),
  from: 'assistant',
  createdAt: new Date().toISOString(),
  ...reply,
})

// A tela Início (6.8): o chat com o assistente.
export default function Assistant() {
  const { user, patient, todayTasks, shift } = useAppContext()
  const [messages, setMessages] = useState<Message[] | null>(null)
  const [thinking, setThinking] = useState(false)
  const end = useRef<HTMLDivElement>(null)

  useEffect(() => {
    getConversation(patient.id).then(setMessages)
  }, [patient.id])

  useEffect(() => {
    if (messages) saveConversation(patient.id, messages)
  }, [patient.id, messages])

  useEffect(() => {
    end.current?.scrollIntoView({ behavior: 'smooth', block: 'end' })
  }, [messages, thinking])

  if (!messages) return null

  const append = (message: Message) =>
    setMessages((list) => [...(list ?? []), message])

  const patch = (id: string, changes: Pick<Message, 'failed' | 'resolved'>) =>
    setMessages(
      (list) =>
        list?.map((message) =>
          message.id === id ? { ...message, ...changes } : message,
        ) ?? null,
    )

  async function ask(id: string, text: string, inShift: boolean) {
    setThinking(true)
    try {
      append(assistantMessage(await sendMessage(patient, text, inShift)))
    } catch {
      patch(id, { failed: true })
    } finally {
      setThinking(false)
    }
  }

  function send(text: string) {
    const id = crypto.randomUUID()
    append({
      id,
      from: 'person',
      createdAt: new Date().toISOString(),
      text,
    })
    return ask(id, text, shift !== null)
  }

  function retry({ id, text }: Message) {
    patch(id, { failed: false })
    ask(id, text, shift !== null)
  }

  function choose(message: Message, option: string) {
    patch(message.id, { resolved: option })
    send(option)
  }

  const late = openTasks(todayTasks ?? []).find(
    ({ status }) => status === 'late',
  )

  return (
    <div className={styles.chat}>
      <div className={styles.scroller}>
        <div className={styles.thread}>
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
                  onChoose={(option) => choose(message, option)}
                />
              </div>
            )
          })}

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
