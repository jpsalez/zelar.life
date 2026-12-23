import type { ReactNode } from 'react'
import { firstName } from '../../../api/auth.ts'
import type { CareRecord, RecordDraft, Task } from '../../../api/records.ts'
import Sheet from '../../../components/Sheet.tsx'
import { useAppContext } from '../useAppContext.ts'
import RecordForm from './forms/RecordForm.tsx'
import SkipForm from './forms/SkipForm.tsx'
import RecordDetails from './RecordDetails.tsx'
import RecordTypeList from './RecordTypeList.tsx'
import TaskDetail from './TaskDetail.tsx'
import { type FormType, STATUS_LABELS, TYPE_LABELS } from './recordLabels.ts'

export type Step = 'detail' | 'form' | 'skip'
export type Selection = { type: FormType; task?: Task; step: Step }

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
  const existing = selection?.task?.record
  const readOnly =
    existing !== undefined && existing.by.name !== firstName(user)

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
    if (task && step === 'skip') {
      return {
        title: 'Não foi feito',
        content: readOnly ? (
          <RecordDetails record={existing} />
        ) : (
          <SkipForm
            key={task.id}
            type={type}
            task={task}
            onSubmit={onSubmit}
            onDone={onClose}
          />
        ),
      }
    }
    return {
      eyebrow:
        task &&
        (task.kind === 'asNeeded'
          ? 'Se necessário'
          : `${task.time} · ${STATUS_LABELS[task.status]}`),
      title: task?.title ?? TYPE_LABELS[type],
      content: readOnly ? (
        <RecordDetails record={existing} />
      ) : (
        <RecordForm
          key={task?.id ?? type}
          type={type}
          task={task}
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
      {content}
    </Sheet>
  )
}
