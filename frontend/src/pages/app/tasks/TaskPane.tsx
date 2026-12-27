import { ChevronLeft } from 'lucide-react'
import InlineNotice from '../../../components/InlineNotice.tsx'
import {
  type Selection,
  useRecordContent,
} from '../records/useRecordContent.tsx'
import workspace from '../Workspace.module.css'
import type { DayRecording } from './useDayRecording.ts'
import styles from './Tasks.module.css'

type TaskPaneProps = {
  selection: Selection | null // null: escolher o que registrar
  recording: DayRecording
  onBack?: () => void
}

// Computador: a tarefa aberta, o formulário dela ou a escolha do que registrar.
export default function TaskPane({
  selection,
  recording,
  onBack,
}: TaskPaneProps) {
  const { eyebrow, title, content } = useRecordContent({
    selection,
    onSelectType: recording.selectType,
    onChangeStep: recording.changeStep,
    onPick: recording.pick,
    onDelete: recording.remove,
    onClose: recording.close,
    onSubmit: recording.save,
    onAddTask: recording.addTask,
  })

  return (
    <div className={styles.pane}>
      {onBack && (
        <button type="button" className="text-action" onClick={onBack}>
          <ChevronLeft size={18} aria-hidden />
          Voltar
        </button>
      )}
      {eyebrow && <p className="label">{eyebrow}</p>}
      <h2 className={workspace.title}>{title}</h2>
      <InlineNotice message={selection?.notice ?? ''} />
      {content}
    </div>
  )
}
