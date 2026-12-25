import type { ReportSentence } from '../../../api/reports.ts'
import patientStyles from '../patient/Patient.module.css'
import styles from './Report.module.css'

type RemovedSentencesProps = {
  sentences: ReportSentence[]
  restoring: boolean
  onRestore: (sentence: ReportSentence) => void
}

// Recolhidas: não saem no relatório, mas dá para devolver.
export default function RemovedSentences({
  sentences,
  restoring,
  onRestore,
}: RemovedSentencesProps) {
  return (
    <details className={styles.details}>
      <summary>Frases tiradas · {sentences.length}</summary>
      <ul>
        {sentences.map((sentence) => (
          <li key={sentence.id}>
            {sentence.text}
            <button
              type="button"
              className={patientStyles.textButton}
              disabled={restoring}
              onClick={() => onRestore(sentence)}
            >
              Devolver
            </button>
          </li>
        ))}
      </ul>
    </details>
  )
}
