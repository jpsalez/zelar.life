import { TriangleAlert } from 'lucide-react'
import type { ReactNode } from 'react'
import type { Task } from '../../../api/records.ts'
import {
  canRecord,
  checkWarning,
  doneText,
  isOpen,
  scheduledOf,
} from '../records/recordData.ts'
import { useAppContext } from '../useAppContext.ts'
import workspace from '../Workspace.module.css'
import AsNeeded from './AsNeeded.tsx'
import { splitDay } from './day.ts'
import ExtraRecords from './ExtraRecords.tsx'
import StatusIcon from './StatusIcon.tsx'
import TaskRow from './TaskRow.tsx'
import styles from './Tasks.module.css'
import type { DayRecording } from './useDayRecording.ts'

const LATE = 'Atrasadas'

type DayListProps = {
  tasks: Task[]
  date: string
  today: string
  patientId: string
  revision: number
  selected: string[] // o que está aberto ao lado
  recording: DayRecording
}

// Computador: o dia inteiro numa lista só, na ordem do que pede atenção.
export default function DayList({
  tasks,
  date,
  today,
  patientId,
  revision,
  selected,
  recording,
}: DayListProps) {
  const { patient } = useAppContext()
  const responsible = patient.role === 'responsible'
  const scheduled = scheduledOf(tasks)
  const isToday = date === today
  const day = splitDay(scheduled, recording.last?.slot)
  const missing = date < today ? 'Sem registro' : 'Previstas'

  function section(title: string, list: Task[]) {
    return (
      list.length > 0 && (
        <section key={title}>
          <h2 className={workspace.group} data-late={title === LATE}>
            {title === LATE && <TriangleAlert size={16} aria-hidden />}
            {title}
          </h2>
          <ul>
            {list.map((task) => (
              <TaskRow
                key={task.id}
                time={task.time ?? ''}
                title={task.title}
                detail={doneText(task)}
                warning={checkWarning(task)}
                selected={selected.includes(task.id)}
                disabled={!task.record && !canRecord(task, today, responsible)}
                onOpen={() => recording.open(task)}
                trailing={task.record && <StatusIcon record={task.record} />}
              />
            ))}
          </ul>
        </section>
      )
    )
  }

  const sections: ReactNode = isToday ? (
    <>
      {section(LATE, day.late)}
      {section(`Agora, ${day.slot}`, day.now)}
      {section('Mais tarde', day.next)}
      {tasks.some(({ asNeeded }) => asNeeded) && (
        <section className={styles.asNeeded}>
          <h2 className={workspace.group}>Se precisar</h2>
          <AsNeeded
            tasks={tasks}
            disabled={false}
            onGive={(task) => recording.check([task])}
          />
        </section>
      )}
      {section('Feitas', day.finished)}
    </>
  ) : (
    <>
      {section(missing, scheduled.filter(isOpen))}
      {section(
        'Feitas',
        scheduled.filter((task) => !isOpen(task)),
      )}
    </>
  )

  return (
    <>
      {sections}
      <ExtraRecords
        patientId={patientId}
        date={date}
        revision={revision}
        selected={selected}
        onOpen={recording.openRecord}
      />
    </>
  )
}
