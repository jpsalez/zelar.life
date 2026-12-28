import { useEffect, useEffectEvent, useRef, useState } from 'react'
import { Link } from 'react-router'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useDictation } from '../../../hooks/useDictation.ts'
import { formatDuration } from '../../../hooks/useRecorder.ts'
import { dropItems } from '../../../offline/outbox.ts'
import { useOnline } from '../../../offline/useOffline.ts'
import { SCREENS } from '../navigation.ts'
import { useAppContext } from '../useAppContext.ts'
import ChatMessage from './ChatMessage.tsx'
import Composer from './Composer.tsx'
import styles from './Talk.module.css'
import type { Talk } from './TalkPanel.tsx'
import TalkRecording from './TalkRecording.tsx'
import Thinking from './Thinking.tsx'
import { useConversation } from './useConversation.ts'
import WaitingMessage from './WaitingMessage.tsx'

type TalkConversationProps = { talk: Talk; onClose: () => void }

// O que foi dito desde que o painel abriu e o que ainda não se resolveu (em
// andamento ou com falha); o resto está no Assistente.
export default function TalkConversation({
  talk: { screen, message },
  onClose,
}: TalkConversationProps) {
  const { patient } = useAppContext()
  const online = useOnline()
  const {
    messages,
    sending,
    thinking,
    waiting,
    send,
    sendKept,
    retry,
    patch,
    replace,
    choose,
  } = useConversation(screen)
  const [before] = useState(
    () =>
      new Set(
        messages
          .filter(({ id, failure }) => !failure && !sending.includes(id))
          .map(({ id }) => id),
      ),
  )
  const [since] = useState(() => new Date().toISOString())
  const [starting, setStarting] = useState(!message)
  const [unheard, setUnheard] = useState(false)
  const closed = useRef(false)
  const end = useRef<HTMLDivElement>(null)
  const root = useRef<HTMLDivElement>(null)
  const dictation = useDictation(patient.id, (heard) => {
    // Fechado enquanto transcrevia: nada é enviado.
    if (closed.current) return
    if (heard.trim()) void send(heard.trim())
    else setUnheard(true)
  })

  const listen = () => void dictation.start().finally(() => setStarting(false))

  function record() {
    setUnheard(false)
    setStarting(true)
    listen()
  }

  const began = useRef(false)
  const begin = useEffectEvent(() => {
    closed.current = false
    if (began.current) return
    began.current = true
    if (message) void send(message)
    else listen()
  })
  useEffect(() => {
    begin()
    return () => {
      closed.current = true
    }
  }, [])

  const said = messages.filter(({ id }) => !before.has(id))
  const kept = waiting.filter(({ createdAt }) => createdAt >= since)
  const recording = dictation.state === 'recording'
  const transcribing = dictation.state === 'transcribing'
  const newest = said.at(-1)
  useEffect(() => {
    if (newest) end.current?.scrollIntoView({ block: 'end' })
  }, [newest, thinking])

  // Os botões da gravação somem: o foco fica no painel.
  function sendRecording() {
    root.current?.focus()
    dictation.stop()
  }

  function cancel() {
    root.current?.focus()
    dictation.cancel()
    setStarting(false)
    if (said.length === 0) onClose()
  }

  const idle = !starting && !recording && !transcribing && !thinking

  return (
    // Quem segue um link para outra tela não precisa mais do painel. Fecha depois
    // do clique do link: antes dele, o link sairia da tela e recarregaria o app.
    <div
      ref={root}
      tabIndex={-1}
      className={styles.talk}
      onClick={(event) => {
        if ((event.target as Element).closest('a[href^="/"]')) onClose()
      }}
    >
      {idle && said.length === 0 && kept.length === 0 && (
        <p className={styles.hint}>
          Fale ou escreva para registrar, perguntar ou procurar.
        </p>
      )}
      {said.map((item) => (
        <div key={item.id} className={styles.entry}>
          {item.from === 'person' && (
            <p className={`label ${styles.said}`}>Você disse</p>
          )}
          <ChatMessage
            message={item}
            onRetry={() => retry(item)}
            onResolve={(resolved) => patch(item.id, { resolved })}
            onReplace={replace}
            onChoose={(option) => choose(item, option)}
          />
        </div>
      ))}
      {kept.map((item) => (
        <WaitingMessage
          key={item.id}
          item={item}
          online={online}
          onSend={() => sendKept(item)}
          onDiscard={() => void dropItems([item])}
        />
      ))}
      <Thinking active={thinking} />
      <div className={styles.footer}>
        <InlineNotice
          message={
            dictation.error ||
            (unheard ? 'Não entendi. Fale de novo ou escreva.' : '')
          }
        />
        {starting || recording ? (
          <TalkRecording
            time={recording ? formatDuration(dictation.seconds) : null}
            onSend={sendRecording}
            onCancel={cancel}
          />
        ) : (
          <>
            {transcribing && (
              <p className={styles.hint} role="status">
                Transcrevendo…
              </p>
            )}
            <Composer
              onSend={send}
              onMic={record}
              disabled={thinking || transcribing}
            />
            <Link
              to={SCREENS.assistant.to}
              className={`text-action ${styles.open}`}
            >
              Abrir no Assistente
            </Link>
          </>
        )}
      </div>
      <div ref={end} />
    </div>
  )
}
