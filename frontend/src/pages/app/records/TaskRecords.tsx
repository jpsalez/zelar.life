import { TriangleAlert } from 'lucide-react'
import { type CareRecord, isSkipped } from '../../../api/records.ts'
import RecordActions from './RecordActions.tsx'
import RecordDetails from './RecordDetails.tsx'
import styles from './RecordDetails.module.css'

type TaskRecordsProps = {
  records: CareRecord[]
  mayChange: (record: CareRecord) => boolean
  onPick: (record: CareRecord, switched?: boolean) => void
  onDelete: (record: CareRecord) => Promise<void>
}

// A mesma dose registrada mais de uma vez: todos à vista, para conferir.
export default function TaskRecords({
  records,
  mayChange,
  onPick,
  onDelete,
}: TaskRecordsProps) {
  return (
    <>
      <p className={styles.warning}>
        <TriangleAlert size={18} aria-hidden />
        Há {records.length} registros desta tarefa. Confira o que aconteceu.
      </p>
      <ul className={styles.records}>
        {records.map((record) => (
          <li key={record.id} className="card">
            <p className="label">
              {record.by.name}{' '}
              {isSkipped(record)
                ? 'marcou que não foi feito'
                : 'marcou como feito'}
            </p>
            <RecordDetails record={record} />
            {mayChange(record) && (
              <RecordActions
                record={record}
                onEdit={() => onPick(record)}
                onSwitch={() => onPick(record, true)}
                onDelete={() => onDelete(record)}
              />
            )}
          </li>
        ))}
      </ul>
    </>
  )
}
