import { useEffect, useRef, useState } from 'react'
import { firstName } from '../../../api/auth.ts'
import { type Reply, type Role, sendMessage } from '../../../api/care.ts'
import { getShortcuts } from '../navigation.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'
import ChatMessage, { type Message } from './ChatMessage.tsx'
import Composer from './Composer.tsx'
import Shortcuts from './Shortcuts.tsx'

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
  family: ['Como ela está hoje?', 'O que aconteceu ontem?'],
}

function greeting() {
  const hour = new Date().getHours()
  if (hour < 12) return 'Bom dia'
  if (hour < 18) return 'Boa tarde'
  return 'Boa noite'
}

// A tela Início (6.8): o chat com o assistente, com atalhos para as telas.
export default function Assistant() {
  const { user, patient, summary } = useAppContext()
  const [messages, setMessages] = useState<Message[]>([])
  const [thinking, setThinking] = useState(false)
  const end = useRef<HTMLDivElement>(null)

  useEffect(() => {
    end.current?.scrollIntoView({ behavior: 'smooth', block: 'end' })
  }, [messages, thinking])

  async function send(text: string) {
    const id = crypto.randomUUID()
    setMessages((list) => [...list, { id, from: 'person', text }])
    setThinking(true)
    try {
      const reply: Reply = await sendMessage(patient, text)
      setMessages((list) => [
        ...list,
        { id: crypto.randomUUID(), from: 'assistant', ...reply },
      ])
    } catch {
      setMessages((list) =>
        list.map((message) =>
          message.id === id ? { ...message, failed: true } : message,
        ),
      )
    } finally {
      setThinking(false)
    }
  }

  function retry(failed: Message) {
    setMessages((list) => list.filter((message) => message.id !== failed.id))
    send(failed.text)
  }

  return (
    <div className={styles.chat}>
      <div className={styles.scroller}>
        <div className={styles.thread}>
          <header className={styles.welcome}>
            <h1>
              {greeting()}, {firstName(user)}
              <span className={styles.accent}>.</span>
            </h1>
            <p>Como posso ajudar com {patient.name} hoje?</p>
          </header>

          <Shortcuts items={getShortcuts(patient.role, summary)} />

          {messages.length === 0 && (
            <div className={styles.suggestions}>
              {SUGGESTIONS[patient.role].map((suggestion) => (
                <button
                  key={suggestion}
                  type="button"
                  className={styles.suggestion}
                  onClick={() => send(suggestion)}
                >
                  {suggestion}
                </button>
              ))}
            </div>
          )}

          {messages.map((message) => (
            <ChatMessage
              key={message.id}
              message={message}
              onRetry={() => retry(message)}
            />
          ))}

          {thinking && (
            <p className={styles.thinking} role="status">
              Pensando
            </p>
          )}
          <div ref={end} />
        </div>
      </div>
      <Composer onSend={send} disabled={thinking} />
    </div>
  )
}
