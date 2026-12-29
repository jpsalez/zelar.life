import { Plus } from 'lucide-react'
import { useState } from 'react'
import { useLocation } from 'react-router'
import { getTasks } from '../../../api/records.ts'
import FormError from '../../../components/FormError.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import UndoToast from '../../../components/UndoToast.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { useDisconnectedRefresh } from '../../../hooks/useDisconnectedRefresh.ts'
import { formatLongDay } from '../../../utils/date.ts'
import AssistantBar from '../assistant/AssistantBar.tsx'
import RecordSheet from '../records/RecordSheet.tsx'
import { scheduledOf } from '../records/recordData.ts'
import { useAppContext } from '../useAppContext.ts'
import AsNeeded from './AsNeeded.tsx'
import DayNavigator from './DayNavigator.tsx'
import DayTasks from './DayTasks.tsx'
import ExtraRecords from './ExtraRecords.tsx'
import styles from './Tasks.module.css'
import TasksWorkspace from './TasksWorkspace.tsx'
import { useArrivedRecord } from './useArrivedRecord.ts'
import { useDayQuery } from './useDayQuery.ts'
import { useDayRecording } from './useDayRecording.ts'
import { useTaskClock } from './useTaskClock.ts'

export default function TasksPage() {
  const { patient, today, revision, refreshSummary, raiseEmergency } =
    useAppContext()
  // Quem vem de um aviso de ontem chega no dia dele; trocado o paciente, não.
  const location = useLocation()
  const arrived = (location.state ?? {}) as {
    date?: string
    patientId?: string
    recordId?: string // o aviso pede para conferir este registro
  }
  const arrivedRecordId =
    arrived.patientId === patient.id ? arrived.recordId : undefined
  // Sem dia escolhido a tela acompanha o hoje, também depois da meia-noite.
  const [picked, setPicked] = useState(
    arrived.date && arrived.date < today && arrived.patientId === patient.id
      ? arrived.date
      : null,
  )
  const date = picked ?? today
  const setDate = (next: string) => setPicked(next === today ? null : next)
  const isDesktop = useIsDesktop()
  const isToday = date === today
  const recording = useDayRecording(patient.id, refreshSummary, raiseEmergency)
  const { last } = recording
  const {
    data: tasks,
    failed,
    retry,
  } = useDayQuery(getTasks, patient.id, date, revision)

  recording.follow(tasks)
  useTaskClock(tasks, refreshSummary) // o "Agora" e as atrasadas
  useDisconnectedRefresh(refreshSummary, failed)
  useArrivedRecord(arrivedRecordId, tasks, recording, setPicked)

  const state = failed ? (
    <StatusMessage
      kind="error"
      message="Não consegui carregar as tarefas."
      onRetry={retry}
    />
  ) : (
    !tasks && <StatusMessage kind="loading" message="Carregando as tarefas…" />
  )
  // O lote de hoje confirma no próprio cartão, se ele estiver à vista.
  const paneTaken =
    isDesktop && (recording.selection !== null || recording.choosingType)
  const toast = last && !(last.slot && isToday && !paneTaken) && (
    <UndoToast
      key={last.added?.id ?? last.ids[0]}
      message={last.message}
      onUndo={recording.undo}
      onExpire={recording.forgetLast}
    />
  )

  if (isDesktop) {
    return (
      <>
        <TasksWorkspace
          tasks={tasks}
          date={date}
          onDate={setDate}
          recording={recording}
        >
          {state}
        </TasksWorkspace>
        {toast}
      </>
    )
  }

  return (
    <div className={styles.page}>
      <div className={styles.day}>
        <header className={styles.head}>
          <div>
            <h1>{isToday ? 'Tarefas' : formatLongDay(date)}</h1>
            {isToday ? (
              <p className={styles.soft}>{formatLongDay(date)}</p>
            ) : (
              <button
                type="button"
                className="text-action"
                onClick={() => setDate(today)}
              >
                Voltar para hoje
              </button>
            )}
          </div>
          <DayNavigator date={date} onChange={setDate} />
        </header>
        <FormError message={recording.error} />
        {state}
        {tasks?.length === 0 && (
          <StatusMessage kind="empty" message="Nada marcado para este dia." />
        )}
        {tasks && tasks.length > 0 && (
          <DayTasks
            tasks={scheduledOf(tasks)}
            isToday={isToday}
            recording={recording}
          />
        )}
        {tasks && (
          <AsNeeded
            tasks={tasks}
            disabled={!isToday}
            onGive={(task) => recording.check([task])}
          />
        )}
        <ExtraRecords
          patientId={patient.id}
          date={date}
          revision={revision}
          onOpen={recording.openRecord}
        />
        {/* Também num dia sem tarefas: uma ocorrência não espera o plano. */}
        {isToday && (
          <button
            type="button"
            className={`text-action ${styles.register}`}
            onClick={recording.chooseType}
          >
            <Plus size={20} aria-hidden />
            Adicionar tarefa
          </button>
        )}
      </div>
      <AssistantBar onAdd={isToday ? recording.chooseType : undefined} />
      {toast}
      <RecordSheet
        selection={recording.selection}
        choosingType={recording.choosingType}
        onSelectType={recording.selectType}
        onChangeStep={recording.changeStep}
        onPick={recording.pick}
        onDelete={recording.remove}
        onClose={recording.close}
        onSubmit={recording.save}
        onAddTask={recording.addTask}
      />
    </div>
  )
}
