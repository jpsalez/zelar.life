import type { Task } from '../../../api/records.ts'
import {
  canRecord,
  checkWarning,
  doneText,
  isOpen,
} from '../records/recordData.ts'
import { useAppContext } from '../useAppContext.ts'
import CheckButton from './CheckButton.tsx'
import { byPeriod, splitDay } from './day.ts'
import FinishedTasks from './FinishedTasks.tsx'
import LateTasks from './LateTasks.tsx'
import NowSlot from './NowSlot.tsx'
import TaskRow from './TaskRow.tsx'
import styles from './Tasks.module.css'
import type { DayRecording } from './useDayRecording.ts'

type DayTasksProps = {
  tasks: Task[]
  isToday: boolean
  recording: DayRecording
}

// Celular: o que é para agora e, embaixo, o resto do dia.
export default function DayTasks({ tasks, isToday, recording }: DayTasksProps) {
  const { patient, today } = useAppContext()
  const { last, locked, check, open, fill, skip } = recording
  const checkButton = (task: Task) => (
    <CheckButton task={task} disabled={locked} onCheck={() => check([task])} />
  )

  if (!isToday) {
    const responsible = patient.role === 'responsible'
    const recordable = (task: Task) =>
      !task.record && canRecord(task, today, responsible)
    const expired = tasks.some(
      (task) => task.date < today && isOpen(task) && !recordable(task),
    )
    return (
      <div>
        {expired && (
          <p className={styles.soft}>
            O prazo de 24 horas para registrar já passou.
          </p>
        )}
        <ul className={styles.list}>
          {tasks.map((task) => (
            <TaskRow
              key={task.id}
              time={task.time ?? ''}
              title={task.title}
              detail={
                task.record
                  ? doneText(task)
                  : task.date < today
                    ? ['Sem registro']
                    : []
              }
              late={!task.record}
              warning={checkWarning(task)}
              disabled={!task.record && !recordable(task)}
              onOpen={() => open(task)}
              trailing={recordable(task) && checkButton(task)}
            />
          ))}
        </ul>
      </div>
    )
  }

  const { slot, late, now, next, finished } = splitDay(tasks, last?.slot)

  return (
    <>
      {slot ? (
        <NowSlot
          slot={slot}
          tasks={now}
          nextTime={next[0]?.time}
          recording={recording}
        />
      ) : (
        <div>
          <h2 className={styles.calm}>
            {late.length ? 'Nada para agora' : 'Tudo em dia'}
          </h2>
          <p className={styles.soft}>
            {next[0]
              ? `Próxima às ${next[0].time}`
              : 'Nada mais marcado para hoje'}
          </p>
        </div>
      )}
      <div>
        {late.length > 0 && (
          <LateTasks tasks={late} onDone={fill} onSkip={skip} />
        )}
        {byPeriod(next).map((period) => (
          <section key={period.title}>
            <h2 className={styles.period}>{period.title}</h2>
            <ul className={styles.list}>
              {period.tasks.map((task) => (
                <TaskRow
                  key={task.id}
                  time={task.time ?? ''}
                  title={task.title}
                  onOpen={() => open(task)}
                  trailing={checkButton(task)}
                />
              ))}
            </ul>
          </section>
        ))}
        {finished.length > 0 && (
          <FinishedTasks tasks={finished} onOpen={open} />
        )}
      </div>
    </>
  )
}
