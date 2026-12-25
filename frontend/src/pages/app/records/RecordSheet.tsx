import type { ReactNode } from 'react'
import type { CareRecord, RecordDraft, Task } from '../../../api/records.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import { useAppContext } from '../useAppContext.ts'
import RecordForm from './forms/RecordForm.tsx'
import SkipForm from './forms/SkipForm.tsx'
import RecordDetails from './RecordDetails.tsx'
import RecordTypeList from './RecordTypeList.tsx'
import TaskDetail from './TaskDetail.tsx'
import { type FormType, STATUS_LABELS, TYPE_LABELS } from './recordLabels.ts'

export type Step = 'detail' | 'form' | 'skip'
export type Selection = {
  type: FormType
  step: Step
  task?: Task
  record?: CareRecord // o que está sendo visto ou corrigido
  title?: string // de um registro avulso
  notice?: string // o registro mudou enquanto se editava
}

type RecordSheetProps = {
  selection: Selection | null
  // Sem seleção, mostra a lista de tipos para escolher.
  choosingType: boolean
  onSelectType: (type: FormType) => void
  onChangeStep: (step: Step) => void
  onClose: () => void
  onSubmit: (draft: RecordDraft, existing?: CareRecord) => Promise<void>
}

// O detalhe, o formulário, o "Não fiz" (ou a lista de tipos): folha de baixo no celular, gaveta lateral
// no computador.
export default function RecordSheet({
  selection,
  choosingType,
  onSelectType,
  onChangeStep,
  onClose,
  onSubmit,
}: RecordSheetProps) {
  const { user } = useAppContext()
  const record = selection?.record
  const readOnly = record !== undefined && record.by.name !== user.name

  function sheetContent(): {
    eyebrow?: string
    title: string
    content: ReactNode
  } {
    if (!selection) {
      return {
        title: 'O que você quer registrar?',
        content: <RecordTypeList onSelect={onSelectType} />,
      }
    }
    const { task, type, step } = selection
    const name = task?.title ?? selection.title ?? TYPE_LABELS[type]
    // Outra versão do registro é outro formulário, com os campos de agora.
    const formKey = `${task?.id ?? record?.id ?? type}:${record?.version}`
    if (task && step === 'detail') {
      return {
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
    if (step === 'skip') {
      return {
        title: 'Não foi feito',
        content: readOnly ? (
          <RecordDetails record={record} />
        ) : (
          <SkipForm
            key={formKey}
            type={type}
            title={name}
            task={task}
            record={record}
            onSubmit={onSubmit}
            onDone={onClose}
          />
        ),
      }
    }
    return {
      eyebrow: task
        ? task.kind === 'asNeeded'
          ? 'Se necessário'
          : `${task.time} · ${STATUS_LABELS[task.status]}`
        : record && 'Registro avulso',
      title: name,
      content: readOnly ? (
        <RecordDetails record={record} />
      ) : (
        <RecordForm
          key={formKey}
          type={type}
          task={task}
          record={record}
          onSubmit={onSubmit}
          onDone={onClose}
        />
      ),
    }
  }
  const { eyebrow, title, content } = sheetContent()

  return (
    <Sheet
      open={selection !== null || choosingType}
      eyebrow={eyebrow}
      title={title}
      onClose={onClose}
    >
      <InlineNotice message={selection?.notice ?? ''} />
      {content}
    </Sheet>
  )
}
