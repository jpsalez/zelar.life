import type { ReactNode } from 'react'
import type { RoutineInput } from '../../../api/plan.ts'
import {
  type CareRecord,
  isSkipped,
  type RecordDraft,
  type Task,
} from '../../../api/records.ts'
import { dayName } from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import RecordForm from './forms/RecordForm.tsx'
import SkipForm from './forms/SkipForm.tsx'
import NewTask from './NewTask.tsx'
import RecordActions from './RecordActions.tsx'
import RecordDetails from './RecordDetails.tsx'
import RecordTypeList from './RecordTypeList.tsx'
import TaskDetail from './TaskDetail.tsx'
import TaskRecords from './TaskRecords.tsx'
import { canChange } from './recordData.ts'
import {
  type FormType,
  STATUS_LABELS,
  toRoutineType,
  TYPE_LABELS,
} from './recordLabels.ts'

// `records`: a mesma dose tem mais de um registro.
export type Step = 'detail' | 'form' | 'skip' | 'records'
export type Selection = {
  type: FormType
  step: Step
  task?: Task
  record?: CareRecord // o que está sendo visto ou corrigido
  title?: string // de um registro avulso
  notice?: string // o registro mudou enquanto se editava
  warned?: boolean // `notice` é o aviso do remédio parecido
}

export type RecordContentProps = {
  selection: Selection | null // sem seleção, a lista de tipos para escolher
  onSelectType: (type: FormType) => void
  onChangeStep: (step: Step) => void
  onPick: (record: CareRecord, switched?: boolean) => void
  onDelete: (record: CareRecord) => Promise<void>
  onClose: () => void
  onSubmit: (
    draft: RecordDraft,
    existing?: CareRecord,
    alarm?: string,
  ) => Promise<void>
  onAddTask: (input: RoutineInput) => Promise<void>
}

type RecordContent = { eyebrow?: string; title: string; content: ReactNode }

// O detalhe, o formulário, o "Não fiz" ou a lista de tipos: numa folha no
// celular, ao lado da lista no computador.
export function useRecordContent({
  selection,
  onSelectType,
  onChangeStep,
  onPick,
  onDelete,
  onClose,
  onSubmit,
  onAddTask,
}: RecordContentProps): RecordContent {
  const { user, today, patient } = useAppContext()
  const record = selection?.record
  const responsible = patient.role === 'responsible'
  const mayChange = (target: CareRecord) =>
    canChange(target, user.name, responsible)
  const readOnly = record !== undefined && !mayChange(record)

  if (!selection) {
    return {
      title: 'Que tarefa?',
      content: <RecordTypeList onSelect={onSelectType} />,
    }
  }
  const { task, type, step } = selection
  const name = task?.title ?? selection.title ?? TYPE_LABELS[type]
  // Outra versão do registro é outro formulário, com os campos de agora.
  const formKey = `${task?.id}:${record?.id ?? type}:${record?.version}`
  // De um dia que já passou, o dia fica à vista em todos os passos.
  const pastDay = task && task.date < today ? dayName(task.date) : undefined
  if (task && step === 'detail') {
    return {
      eyebrow: pastDay,
      title: task.title,
      content: (
        <TaskDetail
          task={task}
          onDone={() => onChangeStep('form')}
          onSkip={() => onChangeStep('skip')}
        />
      ),
    }
  }
  if (task?.record && step === 'records') {
    return {
      eyebrow: pastDay,
      title: task.title,
      content: (
        <TaskRecords
          records={[task.record, ...(task.otherRecords ?? [])]}
          mayChange={mayChange}
          onPick={onPick}
          onDelete={onDelete}
        />
      ),
    }
  }
  // Apagar e trocar "feito" por "não feito", embaixo do que está aberto. Com o
  // formulário já trocado, resta salvar.
  const actions = record &&
    !readOnly &&
    isSkipped(record) === (step === 'skip') && (
      <RecordActions
        record={record}
        onSwitch={() => onChangeStep(step === 'skip' ? 'form' : 'skip')}
        onDelete={() => onDelete(record)}
      />
    )
  if (step === 'skip') {
    return {
      eyebrow: pastDay,
      title: 'Não foi feito',
      content: readOnly ? (
        <RecordDetails record={record} />
      ) : (
        <>
          <SkipForm
            key={formKey}
            type={type}
            title={name}
            task={task}
            record={record}
            onSubmit={onSubmit}
            onDone={onClose}
          />
          {actions}
        </>
      ),
    }
  }
  const recordForm = readOnly ? (
    <RecordDetails record={record} />
  ) : (
    <RecordForm
      key={formKey}
      type={type}
      task={task}
      record={record}
      warned={selection.warned}
      onSubmit={onSubmit}
      onDone={onClose}
    />
  )
  const routineType = !task && !record ? toRoutineType(type) : undefined
  const when =
    task &&
    (task.kind === 'asNeeded'
      ? 'Se necessário'
      : `${task.time} · ${STATUS_LABELS[task.status]}`)
  return {
    eyebrow: task
      ? [pastDay, when].filter(Boolean).join(' · ')
      : record && 'Registro avulso',
    title: name,
    content: routineType ? (
      <NewTask
        key={routineType}
        type={routineType}
        recordForm={recordForm}
        onAdd={onAddTask}
        onDone={onClose}
      />
    ) : (
      <>
        {recordForm}
        {actions}
      </>
    ),
  }
}
