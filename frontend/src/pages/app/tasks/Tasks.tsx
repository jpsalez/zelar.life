import FormError from '../../../components/FormError.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { getTasks } from '../../../api/records.ts'
import DayHeader from '../day/DayHeader.tsx'
import { useDay } from '../day/useDay.ts'
import { useDayQuery } from '../day/useDayQuery.ts'
import { asNeededWarning, isDone, scheduledOf } from '../records/recordData.ts'
import ActionCard from './ActionCard.tsx'
import ExtraRecords from './ExtraRecords.tsx'
import TaskTimeline from './TaskTimeline.tsx'

export default function Tasks() {
  const { patient, today, date, revision, recording } = useDay()
  const { canRecord, error, open, check, chooseType } = recording
  const {
    data: tasks,
    failed,
    retry,
  } = useDayQuery(getTasks, patient.id, date, revision)
  const scheduled = tasks ? scheduledOf(tasks) : []
  const finished = scheduled.filter(isDone).length

  return (
    <>
      <DayHeader
        title="Tarefas"
        summary={
          tasks && (
            <>
              <strong>{finished}</strong> de {scheduled.length} feitas
            </>
          )
        }
        progress={tasks ? finished / (scheduled.length || 1) : undefined}
      />
      <FormError message={error} />
      {failed && (
        <StatusMessage
          kind="error"
          message="Não consegui carregar as tarefas."
          onRetry={retry}
        />
      )}
      {!failed && !tasks && (
        <StatusMessage kind="loading" message="Carregando as tarefas..." />
      )}
      {tasks?.length === 0 && (
        <StatusMessage kind="empty" message="Nada marcado para este dia." />
      )}
      {tasks && tasks.length > 0 && (
        <>
          <TaskTimeline
            key={date}
            tasks={scheduled}
            isToday={date === today}
            canRecord={canRecord}
            onOpen={open}
            onCheck={check}
          />
          {tasks.map((task) => {
            const { asNeeded } = task
            if (!asNeeded) return null
            const warning = asNeededWarning(task)
            return (
              <ActionCard
                key={task.id}
                title={task.title}
                detail={`Se necessário · ${asNeeded.takenLast24h} de ${asNeeded.maxPerDay} em 24 h`}
                warning={warning}
                action={warning ? 'Já foi dada' : 'Dar agora'}
                disabled={!canRecord}
                onAction={() => check(task)}
              />
            )
          })}
        </>
      )}
      {/* Também num dia sem tarefas: uma ocorrência não espera o plano. */}
      {tasks && (
        <ActionCard
          title="Outro registro"
          detail="Sono, ocorrência ou o que não está na lista"
          action="Registrar"
          disabled={!canRecord}
          onAction={chooseType}
        />
      )}
      <ExtraRecords />
    </>
  )
}
