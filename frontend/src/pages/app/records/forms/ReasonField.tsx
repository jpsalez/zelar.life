import { Mic, Square } from 'lucide-react'
import type { Dispatch, SetStateAction } from 'react'
import InlineNotice from '../../../../components/InlineNotice.tsx'
import { useDictation } from '../../../../hooks/useDictation.ts'
import styles from './ReasonField.module.css'

type ReasonFieldProps = {
  value: string
  onChange: Dispatch<SetStateAction<string>>
}

const ERRORS = {
  denied: 'Sem acesso ao microfone. Escreva o motivo.',
  failed: 'Não consegui entender. Tente de novo ou escreva.',
}

const clock = (seconds: number) =>
  `${String(Math.floor(seconds / 60)).padStart(2, '0')}:${String(seconds % 60).padStart(2, '0')}`

// A caixa do motivo: escrita sempre disponível, com o botão de ditar.
export default function ReasonField({ value, onChange }: ReasonFieldProps) {
  const { state, seconds, error, start, stop } = useDictation((text) =>
    onChange((current) => (current ? `${current} ${text}` : text)),
  )
  const recording = state === 'recording'

  return (
    <div className={styles.field}>
      <div className={styles.box}>
        <textarea
          className={styles.text}
          aria-label="Motivo"
          placeholder="Escreva o motivo"
          rows={2}
          value={value}
          onChange={(event) => onChange(event.target.value)}
        />
        <div className={styles.bar}>
          <p role="status" className={styles.status}>
            {recording && (
              <>
                <span className={styles.dot} aria-hidden />
                Gravando {clock(seconds)}
              </>
            )}
            {state === 'transcribing' && 'Transcrevendo...'}
          </p>
          <button
            type="button"
            className={recording ? styles.stop : styles.dictate}
            aria-pressed={recording}
            disabled={state === 'transcribing'}
            onClick={recording ? stop : start}
          >
            {recording ? (
              <Square size={16} aria-hidden />
            ) : (
              <Mic size={18} aria-hidden />
            )}
            {recording ? 'Parar' : 'Ditar'}
          </button>
        </div>
      </div>
      <InlineNotice message={error ? ERRORS[error] : ''} />
    </div>
  )
}
