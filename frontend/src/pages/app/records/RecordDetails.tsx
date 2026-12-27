import {
  type CareRecord,
  isSkipped,
  recordedLate,
} from '../../../api/records.ts'
import { formatClock } from '../../../utils/date.ts'
import { describeData, recordMarks, skippedLabel } from './recordData.ts'
import styles from './RecordDetails.module.css'

// Registro de outra pessoa (ou fora do prazo de edição): só leitura, com o
// histórico de edições.
export default function RecordDetails({ record }: { record: CareRecord }) {
  const author =
    record.by.via === 'assistant' ? 'pelo Assistente' : `por ${record.by.name}`

  return (
    <div className={styles.details}>
      <p className={styles.summary}>
        {isSkipped(record)
          ? `${skippedLabel(record)} · ${record.reason}`
          : describeData(record.data)}
      </p>
      {record.overLimitReason && (
        <p>Fora do limite: {record.overLimitReason}</p>
      )}
      {record.reason && !isSkipped(record) && (
        <p>
          {record.status === 'done' ? 'Motivo do atraso' : 'Motivo'}:{' '}
          {record.reason}
        </p>
      )}
      {record.note && <p>{record.note}</p>}
      <p className={styles.meta}>
        Registrado {author} às {formatClock(new Date(record.at))}
        {recordedLate(record) && ' · registrado depois'}
        {recordMarks(record) && ` · ${recordMarks(record)}`}
      </p>
      {record.corrections.length > 0 && (
        <section>
          <h3 className={styles.heading}>Histórico de edições</h3>
          <ul className={styles.edits}>
            {record.corrections.map((edit) => (
              <li key={edit.at}>
                {edit.name} editou às {formatClock(new Date(edit.at))}. Antes:{' '}
                {describeData(edit.before.data)}. Motivo: {edit.reason}
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
