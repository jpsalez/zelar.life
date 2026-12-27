import { type ExtraRecord, getExtraRecords } from '../../../api/records.ts'
import { formatClock } from '../../../utils/date.ts'
import { describeData, recordMarks } from '../records/recordData.ts'
import { recordTitle } from '../records/recordLabels.ts'
import workspace from '../Workspace.module.css'
import TaskRow from './TaskRow.tsx'
import styles from './Tasks.module.css'
import { useDayQuery } from './useDayQuery.ts'

type ExtraRecordsProps = {
  patientId: string
  date: string
  revision: number
  selected?: string[] // o aberto ao lado, no computador
  onOpen: (extra: ExtraRecord) => void
}

// O que foi registrado fora do horário ("se necessário" e avulsos),
// para conferir e corrigir.
export default function ExtraRecords({
  patientId,
  date,
  revision,
  selected,
  onOpen,
}: ExtraRecordsProps) {
  const { data } = useDayQuery(getExtraRecords, patientId, date, revision)
  if (!data?.length) return null

  return (
    <section>
      <h2 className={selected ? workspace.group : styles.soft}>
        Outros registros
      </h2>
      <ul className={styles.list}>
        {data.map((extra) => {
          const { record, taskTitle } = extra
          const marks = [record.by.name, recordMarks(record)]
          const detail = [
            describeData(record.data),
            marks.filter(Boolean).join(' · '),
          ]
          if (record.overLimitReason) {
            detail.push(`Fora do limite: ${record.overLimitReason}`)
          }
          return (
            <TaskRow
              key={record.id}
              time={formatClock(new Date(record.at))}
              title={taskTitle ?? recordTitle(record.data)}
              detail={detail}
              selected={selected?.includes(record.id)}
              onOpen={() => onOpen(extra)}
            />
          )
        })}
      </ul>
    </section>
  )
}
