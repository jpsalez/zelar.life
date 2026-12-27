import { useState } from 'react'
import { getAiSummary } from '../../../api/handoff.ts'
import { hasCode } from '../../../api/http.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import patientStyles from '../patient/Patient.module.css'
import { useAppContext } from '../useAppContext.ts'
import { isEdited, type Summary } from './drafts.ts'
import styles from './Handoff.module.css'

type SummaryFieldProps = {
  original: string // o resumo por regra
  summary: Summary | null // null enquanto a pessoa não mexe
  onChange: (change: (current: Summary | null) => Summary | null) => void
}

const MAX_LENGTH = 10_000

export default function SummaryField({
  original,
  summary,
  onChange,
}: SummaryFieldProps) {
  const { patient } = useAppContext()
  const [notice, setNotice] = useState('')
  const ai = useAction(async () => {
    setNotice('')
    try {
      const text = await getAiSummary(patient.id)
      if (!text) return setNotice('Não há o que resumir neste turno.')
      // O que a pessoa digitou enquanto esperava fica.
      onChange((current) =>
        isEdited(current) ? current : { base: original, text },
      )
    } catch (error) {
      if (!hasCode(error, 'ai_unavailable')) throw error
      setNotice('O resumo por IA está indisponível agora.')
    }
  })

  function edit(text: string) {
    onChange((current) => ({ base: current?.base ?? original, text }))
  }

  return (
    <section className={`card ${styles.stack}`}>
      <div className={styles.cardHead}>
        <h2 className={styles.cardTitle}>Como foi o dia</h2>
        {summary === null && (
          <button
            type="button"
            className="text-action"
            onClick={() => edit(original)}
          >
            Editar
          </button>
        )}
      </div>
      {summary === null ? (
        <p className={styles.text}>{original || 'Nada foi registrado.'}</p>
      ) : (
        <textarea
          className={patientStyles.textArea}
          aria-label="Como foi o dia"
          rows={6}
          maxLength={MAX_LENGTH}
          value={summary.text}
          onChange={(event) => edit(event.target.value)}
        />
      )}
      {!patient.assistantOff && original && !isEdited(summary) && (
        <button
          type="button"
          className={`text-action ${styles.end}`}
          disabled={ai.pending}
          onClick={ai.run}
        >
          {ai.pending ? 'Resumindo…' : 'Resumir com IA'}
        </button>
      )}
      <InlineNotice message={notice} />
      <FormError message={ai.error} />
    </section>
  )
}
