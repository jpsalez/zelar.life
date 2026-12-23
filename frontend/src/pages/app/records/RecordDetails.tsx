import type { CareRecord } from '../../../api/records.ts'
import { formatClock } from '../../../utils/date.ts'
import { describeData, recordMarks } from './recordData.ts'
import styles from './RecordDetails.module.css'

// Registro de outra pessoa (ou fora do prazo de edição): só leitura, com o
// histórico de edições.
export default function RecordDetails({ record }: { record: CareRecord }) {
  const author =
    record.by.via === 'assistant' ? 'pelo Assistente' : `por ${record.by.name}`

  return (
    <div className={styles.details}>
      <p className={styles.summary}>
        {record.skipped
          ? `Não feita · ${record.skipped.reason}`
          : describeData(record.data)}
      </p>
      {record.overLimit && <p>Fora do limite: {record.overLimit.reason}</p>}
      <p className={styles.meta}>
        Registrado {author} às {formatClock(new Date(record.at))}
        {record.recordedLate && ' · registrado depois'}
        {recordMarks(record) && ` · ${recordMarks(record)}`}
      </p>
      {record.edits.length > 0 && (
        <section>
          <h3 className={styles.heading}>Histórico de edições</h3>
          <ul className={styles.edits}>
            {record.edits.map((edit) => (
              <li key={edit.at}>
                {edit.name} editou às {formatClock(new Date(edit.at))}. Antes:{' '}
                {describeData(edit.before)}
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
