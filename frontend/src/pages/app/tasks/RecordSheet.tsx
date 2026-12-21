import { firstName } from '../../../api/auth.ts'
import type { CareRecord, RecordDraft, Task } from '../../../api/records.ts'
import Sheet from '../../../components/Sheet.tsx'
import { useAppContext } from '../useAppContext.ts'
import RecordForm from './forms/RecordForm.tsx'
import RecordDetails from './RecordDetails.tsx'
import RecordTypeList from './RecordTypeList.tsx'
import { type FormType, TYPE_LABELS } from './recordLabels.ts'

export type Selection = { type: FormType; task?: Task }

type RecordSheetProps = {
  selection: Selection | null
  // Sem seleção, mostra a lista de tipos para escolher.
  choosingType: boolean
  onSelectType: (type: FormType) => void
  onClose: () => void
  onSubmit: (draft: RecordDraft, existing?: CareRecord) => Promise<void>
}

// O formulário (ou a lista de tipos) num painel que sobe do rodapé no celular e
// vira diálogo a partir de 600px.
export default function RecordSheet({
  selection,
  choosingType,
  onSelectType,
  onClose,
  onSubmit,
}: RecordSheetProps) {
  const { user, shift } = useAppContext()
  const existing = selection?.task?.record
  const readOnly =
    existing !== undefined && existing.by.name !== firstName(user)

  function sheetContent() {
    if (!selection) {
      return {
        title: 'O que você quer registrar?',
        content: <RecordTypeList disabled={!shift} onSelect={onSelectType} />,
      }
    }
    return {
      title: selection.task?.title ?? TYPE_LABELS[selection.type],
      content: readOnly ? (
        <RecordDetails record={existing} />
      ) : (
        <RecordForm
          key={selection.task?.id ?? selection.type}
          type={selection.type}
          task={selection.task}
          onSubmit={onSubmit}
          onDone={onClose}
        />
      ),
    }
  }
  const { title, content } = sheetContent()

  return (
    <Sheet
      open={selection !== null || choosingType}
      title={title}
      onClose={onClose}
    >
      {content}
    </Sheet>
  )
}
