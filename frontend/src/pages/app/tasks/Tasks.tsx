import { Plus } from 'lucide-react'
import { useState } from 'react'
import { useLocation, useNavigate } from 'react-router'
import type { Task } from '../../../api/records.ts'
import DayNavigator from '../../../components/DayNavigator.tsx'
import Dock from '../../../components/Dock.tsx'
import FormError from '../../../components/FormError.tsx'
import PageHeader from '../../../components/PageHeader.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { todayISO } from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import RecordSheet, { type Selection } from './RecordSheet.tsx'
import { canQuickRecord, defaultData } from './recordData.ts'
import { toFormType } from './recordLabels.ts'
import ShiftBanner from './ShiftBanner.tsx'
import styles from './Tasks.module.css'
import TaskList from './TaskList.tsx'
import { SAVE_ERROR, useRecorder } from './useRecorder.tsx'
import { useTasks } from './useTasks.ts'

function dayOf(date: string) {
  const today = todayISO()
  if (date < today) return 'past'
  return date === today ? 'today' : 'future'
}

export default function Tasks() {
  const { patient, shift, refreshSummary } = useAppContext()
  // O atalho "Registrar" do Assistente chega aqui com #registrar.
  const { hash } = useLocation()
  const navigate = useNavigate()
  const [date, setDate] = useState(todayISO)
  const [selection, setSelection] = useState<Selection | null>(null)
  const [choosingType, setChoosingType] = useState(hash === '#registrar')
  const [error, setError] = useState('')
  const { tasks, failed, reload, retry } = useTasks(patient.id, date)
  const recorder = useRecorder(patient.id, () => {
    refreshSummary()
    reload()
  })

  const today = todayISO()
  const canRecord = shift !== null && date === today

  function closeSheet() {
    setSelection(null)
    setChoosingType(false)
    if (hash) navigate('/tarefas', { replace: true })
  }

  const chooseType = () => setChoosingType(true)

  function showDetails(task: Task) {
    const type = toFormType(task.recordType)
    if (type) setSelection({ type, task })
  }

  // Um toque registra com os valores padrão; o que exige valores abre o formulário.
  async function check(task: Task) {
    const type = toFormType(task.recordType)
    if (!type) return
    if (!canQuickRecord(task)) {
      setSelection({ type, task })
      return
    }
    setError('')
    try {
      await recorder.save({
        taskId: task.id,
        at: new Date().toISOString(),
        data: defaultData(type, task),
      })
    } catch {
      setError(SAVE_ERROR)
    }
  }

  return (
    <div className={styles.page}>
      <PageHeader title="Tarefas">
        <button
          type="button"
          className={`button ${styles.headerAction}`}
          onClick={chooseType}
        >
          <Plus size={18} aria-hidden />
          Registrar
        </button>
      </PageHeader>
      <ShiftBanner />
      <DayNavigator
        date={date}
        onChange={(next) => {
          setDate(next)
          closeSheet()
        }}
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
        <TaskList
          key={date}
          tasks={tasks}
          day={dayOf(date)}
          canRecord={canRecord}
          onOpen={showDetails}
          onCheck={check}
        />
      )}
      <Dock>
        {recorder.toast}
        <button
          type="button"
          className={`button ${styles.floating}`}
          onClick={chooseType}
        >
          <Plus size={20} aria-hidden />
          Registrar
        </button>
      </Dock>
      <RecordSheet
        selection={selection}
        choosingType={choosingType}
        onSelectType={(type) => setSelection({ type })}
        onClose={closeSheet}
        onSubmit={recorder.save}
      />
    </div>
  )
}
