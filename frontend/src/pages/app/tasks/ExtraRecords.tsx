import { type ExtraRecord, getExtraRecords } from '../../../api/records.ts'
import Timeline from '../../../components/Timeline.tsx'
import TimelineRow from '../../../components/TimelineRow.tsx'
import { formatClock } from '../../../utils/date.ts'
import { useDay } from '../day/useDay.ts'
import { useDayQuery } from '../day/useDayQuery.ts'
import { describeData, recordMarks } from '../records/recordData.ts'
import { recordTitle } from '../records/recordLabels.ts'

// O que foi registrado fora da régua ("se necessário" e "Outro registro"), para
// conferir e corrigir.
export default function ExtraRecords() {
  const { patient, date, revision, recording } = useDay()
  const { data } = useDayQuery(getExtraRecords, patient.id, date, revision)
  if (!data?.length) return null

  function open({ record, taskTitle }: ExtraRecord) {
    recording.open({
      id: record.id,
      kind: 'asNeeded',
      recordType: record.data.type,
      title: taskTitle ?? recordTitle(record.data),
      time: formatClock(new Date(record.at)),
      status: 'done',
      record,
    })
  }

  return (
    <section>
      <h2 className="label">Registros avulsos</h2>
      <Timeline>
        {data.map((extra) => {
          const { record, taskTitle } = extra
          const time = formatClock(new Date(record.at))
          const marks = [record.by.name, recordMarks(record)]
          const detail = [
            describeData(record.data),
            marks.filter(Boolean).join(' · '),
          ]
          if (record.overLimit) {
            detail.push(`Fora do limite: ${record.overLimit.reason}`)
          }
          return (
            <TimelineRow
              key={record.id}
              time={time}
              title={taskTitle ?? recordTitle(record.data)}
              detail={detail}
              variant="done"
              onOpen={() => open(extra)}
            />
          )
        })}
      </Timeline>
    </section>
  )
}
