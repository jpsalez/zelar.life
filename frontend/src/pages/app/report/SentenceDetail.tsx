import { useCallback, useState } from 'react'
import {
  changeSentence,
  getSources,
  type ReportSentence,
} from '../../../api/reports.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import { formatWhen } from './labels.ts'
import styles from './Report.module.css'
import type { EditingProps } from './ReportView.tsx'
import TextForm from './TextForm.tsx'
import { useSave } from './useSave.ts'

const MAX_LENGTH = 500

type SentenceDetailProps = EditingProps & {
  sentence: ReportSentence
  removing: boolean
  removeError: string
  removeConflict: string
  onRemove: () => void
}

// A frase, os registros de onde ela veio e o que dá para fazer com ela.
export default function SentenceDetail({
  sentence,
  report,
  onSave,
  warning,
  removing,
  removeError,
  removeConflict,
  onRemove,
}: SentenceDetailProps) {
  const [editing, setEditing] = useState(false)
  const { conflict, save } = useSave(onSave)
  const load = useCallback(
    () => getSources(report.id, sentence.sources),
    [report.id, sentence.sources],
  )
  const { data, failed, reload } = useLoad(load)

  return (
    <div className={styles.sheet}>
      <InlineNotice message={conflict || removeConflict} />
      <InlineNotice message={warning} />
      {/* No conflito, o gravado aparece acima do que foi digitado. */}
      {(!editing || conflict) && <p className={styles.wrap}>{sentence.text}</p>}
      {editing && (
        <TextForm
          label="Frase"
          initial={sentence.text}
          maxLength={MAX_LENGTH}
          onSubmit={async (text) => {
            const change = () => changeSentence(report, sentence.id, { text })
            if (await save(change)) setEditing(false)
          }}
        />
      )}
      {sentence.originalText && (
        <details className={styles.details}>
          <summary>Ver original</summary>
          <p className={styles.wrap}>{sentence.originalText}</p>
        </details>
      )}
      {failed && (
        <StatusMessage
          kind="error"
          message="Não deu para abrir os registros."
          onRetry={reload}
        />
      )}
      {!failed && !data && (
        <StatusMessage kind="loading" message="Carregando…" />
      )}
      <ul className={styles.sources}>
        {data?.map((source) => (
          <li key={source.id}>
            {source.description}
            <small>
              {formatWhen(source.at)} · {source.by}
            </small>
          </li>
        ))}
      </ul>
      <FormError message={removeError} />
      {!editing && (
        <div className={patientStyles.rowActions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={() => setEditing(true)}
          >
            Editar
          </button>
          <button
            type="button"
            className={patientStyles.textButton}
            disabled={removing}
            onClick={onRemove}
          >
            Tirar
          </button>
        </div>
      )}
    </div>
  )
}
