import { Mic, Square } from 'lucide-react'
import type { Dispatch, SetStateAction } from 'react'
import InlineNotice from '../../../../components/InlineNotice.tsx'
import { useDictation } from '../../../../hooks/useDictation.ts'
import { useAppContext } from '../../useAppContext.ts'
import styles from './ReasonField.module.css'

type ReasonFieldProps = {
  value: string
  onChange: Dispatch<SetStateAction<string>>
  label?: string
  placeholder?: string
  maxLength?: number
}

const clock = (seconds: number) =>
  `${String(Math.floor(seconds / 60)).padStart(2, '0')}:${String(seconds % 60).padStart(2, '0')}`

// Uma caixa de texto curta (o motivo, o recado): escrita sempre disponível, com
// o botão de ditar.
export default function ReasonField({
  value,
  onChange,
  label = 'Motivo',
  placeholder = 'Escreva o motivo',
  maxLength = 500,
}: ReasonFieldProps) {
  const { patient } = useAppContext()
  const { state, seconds, error, start, stop } = useDictation(
    patient.id,
    (text) =>
      onChange((current) =>
        (current ? `${current} ${text}` : text).slice(0, maxLength),
      ),
  )
  const recording = state === 'recording'

  return (
    <div className={styles.field}>
      <div className={styles.box}>
        <textarea
          className={styles.text}
          aria-label={label}
          placeholder={placeholder}
          rows={2}
          maxLength={maxLength}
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
          {/* A transcrição é feita pela IA: exige o consentimento. */}
          {!patient.assistantOff && (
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
          )}
        </div>
      </div>
      <InlineNotice message={error} />
    </div>
  )
}
