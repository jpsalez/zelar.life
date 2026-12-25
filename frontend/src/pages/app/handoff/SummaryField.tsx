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
    <section>
      <h2 className={`label ${styles.title}`}>Resumo do turno</h2>
      {summary === null ? (
        <p className={styles.text}>{original || 'Nada foi registrado.'}</p>
      ) : (
        <textarea
          className={patientStyles.textArea}
          aria-label="Resumo do turno"
          rows={6}
          maxLength={MAX_LENGTH}
          value={summary.text}
          onChange={(event) => edit(event.target.value)}
        />
      )}
      <div className={styles.links}>
        {summary === null && (
          <button
            type="button"
            className={patientStyles.textButton}
            onClick={() => edit(original)}
          >
            Editar
          </button>
        )}
        {!patient.assistantOff && original && !isEdited(summary) && (
          <button
            type="button"
            className={patientStyles.textButton}
            disabled={ai.pending}
            onClick={ai.run}
          >
            {ai.pending ? 'Resumindo…' : 'Resumir com IA'}
          </button>
        )}
      </div>
      <InlineNotice message={notice} />
      <FormError message={ai.error} />
    </section>
  )
}
