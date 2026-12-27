import { ArrowUp, Mic, Plus } from 'lucide-react'
import { type FormEvent, useState } from 'react'
import { useDictation } from '../../../hooks/useDictation.ts'
import { formatDuration } from '../../../hooks/useRecorder.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'

type ComposerProps = {
  onSend: (text: string) => void
  onAdd?: () => void
  // Falar fica por conta de quem chama, em vez de ditar no campo.
  onMic?: () => void
  disabled?: boolean
}

export default function Composer({
  onSend,
  onAdd,
  onMic,
  disabled,
}: ComposerProps) {
  const { patient } = useAppContext()
  const [text, setText] = useState('')
  const dictation = useDictation(patient.id, (heard) =>
    setText((current) => [current, heard].filter(Boolean).join(' ')),
  )
  const recording = dictation.state === 'recording'
  const transcribing = dictation.state === 'transcribing'
  const canSend = text.trim() !== '' && dictation.state === 'idle'

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canSend || disabled) return
    onSend(text.trim())
    setText('')
  }

  return (
    <form className={styles.composer} onSubmit={handleSubmit}>
      {dictation.error && (
        <p className={styles.hint} role="alert">
          {dictation.error}
        </p>
      )}
      <div className={styles.field}>
        {onAdd && (
          <button
            type="button"
            className={styles.add}
            aria-label="Adicionar tarefa"
            onClick={onAdd}
          >
            <Plus size={22} aria-hidden />
          </button>
        )}
        <textarea
          rows={1}
          readOnly={disabled}
          value={text}
          aria-label="Mensagem"
          maxLength={4000}
          placeholder={
            recording
              ? 'Ouvindo…'
              : transcribing
                ? 'Transcrevendo…'
                : 'Escreva ou fale'
          }
          onChange={(event) => setText(event.target.value)}
          onKeyDown={(event) => {
            if (event.key !== 'Enter' || event.shiftKey) return
            event.preventDefault()
            event.currentTarget.form?.requestSubmit()
          }}
        />
        {recording && (
          <span className={styles.timer}>
            {formatDuration(dictation.seconds)}
          </span>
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
            aria-pressed={recording}
            aria-label={recording ? 'Parar de ouvir' : 'Falar'}
            disabled={transcribing || (onMic && disabled)}
            onClick={onMic ?? (recording ? dictation.stop : dictation.start)}
          >
            <Mic size={20} aria-hidden />
          </button>
        )}
      </div>
    </form>
  )
}
