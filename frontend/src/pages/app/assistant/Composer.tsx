import { ArrowUp, Mic } from 'lucide-react'
import { type FormEvent, useState } from 'react'
import { useSpeechRecognition } from '../../../hooks/useSpeechRecognition.ts'
import styles from './Assistant.module.css'

type ComposerProps = { onSend: (text: string) => void; disabled: boolean }

const formatTime = (seconds: number) =>
  `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`

export default function Composer({ onSend, disabled }: ComposerProps) {
  const [text, setText] = useState('')
  const speech = useSpeechRecognition((heard) =>
    setText((current) => [current, heard].filter(Boolean).join(' ')),
  )
  const canSend = text.trim() !== '' && !speech.listening

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canSend || disabled) return
    onSend(text.trim())
    setText('')
  }

  return (
    <form className={styles.composer} onSubmit={handleSubmit}>
      {speech.error && (
        <p className={styles.hint} role="alert">
          {speech.error}
        </p>
      )}
      <div className={styles.field}>
        <textarea
          rows={1}
          readOnly={disabled}
          value={text}
          aria-label="Mensagem"
          placeholder={speech.listening ? 'Ouvindo…' : 'Escreva ou fale…'}
          onChange={(event) => setText(event.target.value)}
          onKeyDown={(event) => {
            if (event.key !== 'Enter' || event.shiftKey) return
            event.preventDefault()
            event.currentTarget.form?.requestSubmit()
          }}
        />
        {speech.listening && (
          <span className={styles.timer}>{formatTime(speech.seconds)}</span>
        )}
        {canSend ? (
          <button
            type="submit"
            className={styles.send}
            disabled={disabled}
            aria-label="Enviar"
          >
            <ArrowUp size={20} aria-hidden />
          </button>
        ) : (
          <button
            type="button"
            className={styles.mic}
            aria-pressed={speech.listening}
            aria-label={speech.listening ? 'Parar de ouvir' : 'Falar'}
            onClick={speech.toggle}
          >
            <Mic size={20} aria-hidden />
          </button>
        )}
      </div>
    </form>
  )
}
