import { ArrowUp } from 'lucide-react'
import { useEffect, useRef } from 'react'
import styles from './Talk.module.css'

type TalkRecordingProps = {
  time: string | null // nulo enquanto o microfone abre
  heard: string
  onSend: () => void
  onCancel: () => void
}

export default function TalkRecording({
  time,
  heard,
  onSend,
  onCancel,
}: TalkRecordingProps) {
  const send = useRef<HTMLButtonElement>(null)
  const ready = time !== null

  // O próximo passo é enviar: com o teclado, basta o Enter.
  useEffect(() => {
    if (ready) send.current?.focus()
  }, [ready])

  return (
    <div className={styles.recording}>
      <p className={styles.status}>
        {ready && <span className={styles.dot} aria-hidden />}
        <span role="status">{ready ? 'Gravando' : 'Abrindo o microfone…'}</span>
        {time}
      </p>
      {heard && <p>{heard}</p>}
      <div className={styles.actions}>
        <button
          type="button"
          className="button button-secondary"
          onClick={onCancel}
        >
          Cancelar
        </button>
        <button
          ref={send}
          type="button"
          className="button"
          disabled={!ready}
          onClick={onSend}
        >
          <ArrowUp size={20} aria-hidden />
          Enviar
        </button>
      </div>
    </div>
  )
}
