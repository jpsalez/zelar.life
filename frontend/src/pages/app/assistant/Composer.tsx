import { ArrowUp, Mic, Plus, X } from 'lucide-react'
import { type FormEvent, useEffect, useRef, useState } from 'react'
import { useDictation } from '../../../hooks/useDictation.ts'
import { formatDuration } from '../../../hooks/useRecorder.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'

type ComposerProps = {
  onSend: (text: string) => void
  onAdd?: () => void
  // Falar fica por conta de quem chama, em vez de gravar no campo.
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
  const [unheard, setUnheard] = useState(false)
  // Um toque na seta envia o que foi dito.
  const dictation = useDictation(patient.id, (heard) => {
    if (!heard.trim()) return setUnheard(true)
    onSend(heard.trim())
  })
  const field = useRef<HTMLTextAreaElement>(null)
  // As últimas palavras ouvidas ficam à vista.
  useEffect(() => {
    if (dictation.heard) field.current?.scrollTo(0, field.current.scrollHeight)
  }, [dictation.heard])
  const recording = dictation.state === 'recording'
  const transcribing = dictation.state === 'transcribing'
  const dictating = recording || transcribing
  const canSend = text.trim() !== '' && !dictating

  const error =
    dictation.error || (unheard ? 'Não entendi. Fale de novo ou escreva.' : '')

  function listen() {
    setUnheard(false)
    void dictation.start()
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!canSend || disabled) return
    setUnheard(false)
    onSend(text.trim())
    setText('')
  }

  return (
    <form className={styles.composer} onSubmit={handleSubmit}>
      {error && (
        <p className={styles.hint} role="alert">
          {error}
        </p>
      )}
      <div className={styles.field}>
        {recording && (
          <button
            type="button"
            className={styles.add}
            aria-label="Cancelar gravação"
            onClick={dictation.cancel}
          >
            <X size={22} aria-hidden />
          </button>
        )}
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
          ref={field}
          rows={1}
          readOnly={disabled || dictating}
          value={dictating ? dictation.heard : text}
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
            data-recording={recording || undefined}
            aria-label={dictating ? 'Enviar' : 'Falar'}
            disabled={transcribing || disabled}
            onClick={onMic ?? (recording ? dictation.stop : listen)}
          >
            {dictating ? (
              <ArrowUp size={20} aria-hidden />
            ) : (
              <Mic size={20} aria-hidden />
            )}
          </button>
        )}
      </div>
    </form>
  )
}
