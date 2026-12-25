import { useState } from 'react'
import { isSkipped, type Task } from '../../../api/records.ts'
import Timeline from '../../../components/Timeline.tsx'
import TimelineNow from '../../../components/TimelineNow.tsx'
import TimelineRow from '../../../components/TimelineRow.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { clockNow } from '../../../utils/date.ts'
import { doneText, isOpen } from '../records/recordData.ts'
import TaskAction from './TaskAction.tsx'

type TaskTimelineProps = {
  tasks: Task[]
  isToday: boolean
  canRecord: boolean
  onOpen: (task: Task) => void
  onCheck: (task: Task) => void
}

// No computador as feitas ficam na régua, esmaecidas; no celular ficam
// recolhidas atrás de "N feitas".
function rowStyle(task: Task): {
  variant?: 'late' | 'done' | 'skipped'
  detail?: string[]
} {
  if (task.record) {
    const variant = isSkipped(task.record) ? 'skipped' : 'done'
    return { variant, detail: doneText(task) }
  }
  if (task.status === 'late') {
    return { variant: 'late', detail: ['Atrasada'] }
  }
  return {}
}

export default function TaskTimeline({
  tasks,
  isToday,
  canRecord,
  onOpen,
  onCheck,
}: TaskTimelineProps) {
  const isDesktop = useIsDesktop()
  const [showDone, setShowDone] = useState(() => !isToday || isDesktop)
  const finished = tasks.filter((task) => !isOpen(task)).length
  const visible = tasks.filter((task) => showDone || isOpen(task))
  const now = clockNow()
  const nowIndex = visible.findIndex(({ time = '' }) => time > now)

  const rows = visible.map((task) => (
    <TimelineRow
      key={task.id}
      time={task.time ?? ''}
      title={task.title}
      {...rowStyle(task)}
      onOpen={() => onOpen(task)}
      disabled={!canRecord && !task.record}
      trailing={
        <TaskAction
          task={task}
          canRecord={canRecord}
          onCheck={() => onCheck(task)}
        />
      }
    />
  ))
  return (
    <Timeline>
      {!showDone && finished > 0 && (
        <TimelineRow
          time=""
          title={`${finished} feitas · mostrar`}
          variant="event"
          onOpen={() => setShowDone(true)}
        />
      )}
      {isToday
        ? rows.toSpliced(
            nowIndex < 0 ? rows.length : nowIndex,
            0,
            <TimelineNow key="now" />,
          )
        : rows}
    </Timeline>
  )
}
