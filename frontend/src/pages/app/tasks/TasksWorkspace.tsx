import { type ReactNode, useEffect, useRef, useState } from 'react'
import type { Task } from '../../../api/records.ts'
import FormError from '../../../components/FormError.tsx'
import { formatLongDay } from '../../../utils/date.ts'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import { canRecord, isOpen, scheduledOf } from '../records/recordData.ts'
import { useAppContext } from '../useAppContext.ts'
import workspace from '../Workspace.module.css'
import { splitDay } from './day.ts'
import DayList from './DayList.tsx'
import DiscardDialog from './DiscardDialog.tsx'
import DayNavigator from './DayNavigator.tsx'
import NowSlot from './NowSlot.tsx'
import TaskPane from './TaskPane.tsx'
import styles from './Tasks.module.css'
import { type DayRecording, selectionOf } from './useDayRecording.ts'

type TasksWorkspaceProps = {
  tasks: Task[] | null
  date: string
  onDate: (date: string) => void
  recording: DayRecording
  children: ReactNode // carregando ou erro
}

// Computador: à esquerda o dia; à direita o que está aberto e, sem escolha, o
// que é para fazer agora.
export default function TasksWorkspace({
  tasks,
  date,
  onDate,
  recording,
  children,
}: TasksWorkspaceProps) {
  const { patient, today, revision } = useAppContext()
  const { choosingType } = recording
  const isToday = date === today
  const { slot, late, now, next } = splitDay(
    isToday ? scheduledOf(tasks ?? []) : [],
    isToday ? recording.last?.slot : undefined,
  )
  const { selection } = recording
  const chosen = selection !== null || choosingType
  const showNow = !chosen && slot !== undefined
  // Sem nada para agora, a atrasada mais antiga pede resposta.
  const suggested = chosen || showNow ? undefined : late[0]
  const selected = showNow
    ? now.map(({ id }) => id)
    : [selection?.task?.id ?? selection?.record?.id ?? suggested?.id ?? '']

  // O que foi escrito e não salvo só se perde com a confirmação da pessoa.
  const [typed, setTyped] = useState(false)
  const [leaving, setLeaving] = useState<(() => void) | null>(null)
  function close() {
    setTyped(false)
    recording.close()
  }
  function leave(next: () => void) {
    if (typed) setLeaving(() => next)
    else next()
  }

  // O botão usado some com o que ele fechou: o foco vai para o painel.
  const pane = useRef<HTMLElement>(null)
  const wasChosen = useRef(chosen)
  useEffect(() => {
    if (wasChosen.current === chosen) return
    wasChosen.current = chosen
    if (document.activeElement === document.body) pane.current?.focus()
  }, [chosen])

  // Do formulário para o detalhe; do tipo escolhido para a lista de tipos.
  function back() {
    setTyped(false)
    const { task, record, step } = selection ?? {}
    if (task?.time && !record && step !== 'detail') {
      recording.changeStep('detail')
    } else if (selection && !task && !record) recording.chooseType()
    else close()
  }

  function otherDayText() {
    if (date > today) return 'Estas tarefas abrem para registro no dia.'
    const open = scheduledOf(tasks ?? []).filter(isOpen)
    const responsible = patient.role === 'responsible'
    if (open.some((task) => canRecord(task, today, responsible))) {
      return 'Escolha uma tarefa sem registro para anotar o que aconteceu.'
    }
    const expired = 'O prazo de 24 horas para registrar já passou.'
    if (tasks?.some(({ record }) => record)) {
      const see = 'Escolha uma tarefa feita para ver o registro.'
      return open.length ? `${see} ${expired}` : see
    }
    return open.length ? expired : 'Nenhuma tarefa foi registrada neste dia.'
  }

  function content() {
    if (chosen) {
      return (
        <TaskPane
          selection={selection}
          recording={{ ...recording, close }}
          onBack={() => leave(back)}
        />
      )
    }
    if (!tasks) return null
    if (suggested) {
      return (
        <TaskPane
          selection={selectionOf(suggested)}
          recording={{
            ...recording,
            changeStep: (step) =>
              step === 'skip'
                ? recording.skip(suggested)
                : recording.fill(suggested),
          }}
        />
      )
    }
    if (slot) {
      return (
        <NowSlot
          slot={slot}
          tasks={now}
          nextTime={next[0]?.time}
          recording={recording}
        />
      )
    }
    if (!isToday) {
      return <p className={styles.soft}>{otherDayText()}</p>
    }
    return (
      <>
        <h2 className={workspace.title}>Tudo em dia</h2>
        <p className={styles.soft}>
          {next[0]
            ? `Próxima às ${next[0].time}: ${next[0].title}`
            : 'Nada mais marcado para hoje.'}
        </p>
      </>
    )
  }

  const changeDate = (next: string) =>
    leave(() => {
      close()
      onDate(next)
    })

  return (
    <div className={patientStyles.page}>
      <PageHead
        title="Tarefas"
        addLabel={isToday ? 'Adicionar tarefa' : undefined}
        onAdd={() => leave(recording.chooseType)}
      >
        <DayNavigator date={date} onChange={changeDate}>
          <span className={styles.date}>{formatLongDay(date)}</span>
        </DayNavigator>
        {!isToday && (
          <button
            type="button"
            className="text-action"
            onClick={() => changeDate(today)}
          >
            Voltar para hoje
          </button>
        )}
      </PageHead>
      <FormError message={recording.error} />
      <div className={workspace.workspace}>
        <div className={`${workspace.list} ${styles.dayList}`}>
          {children}
          {tasks?.length === 0 && (
            <p className={styles.soft}>Nada marcado para este dia.</p>
          )}
          {tasks && (
            <DayList
              tasks={tasks}
              date={date}
              today={today}
              patientId={patient.id}
              revision={revision}
              selected={selected}
              recording={{
                ...recording,
                open: (task) => leave(() => recording.open(task)),
                openRecord: (extra) => leave(() => recording.openRecord(extra)),
                check: async (due) => leave(() => void recording.check(due)),
              }}
            />
          )}
        </div>
        <section
          ref={pane}
          tabIndex={-1}
          className={workspace.detail}
          aria-label="Tarefa aberta"
          onInput={() => setTyped(true)}
        >
          {content()}
        </section>
      </div>
      <DiscardDialog
        open={leaving !== null}
        onStay={() => setLeaving(null)}
        onDiscard={() => {
          setLeaving(null)
          close()
          leaving?.()
        }}
      />
    </div>
  )
}
