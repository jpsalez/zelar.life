import { Lightbulb, NotebookPen, Package, Pill } from 'lucide-react'
import { Link } from 'react-router'
import { type Message, type Saved, undoSaved } from '../../../api/assistant.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { SCREENS } from '../navigation.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'

const ICONS = {
  record: Pill,
  note: NotebookPen,
  supply: Package,
  fact: Lightbulb,
  handoffNote: NotebookPen,
}
const UNDONE: Record<Saved['kind'], string> = {
  record: 'Registro desfeito',
  note: 'Registro desfeito',
  supply: 'Desfeito',
  fact: 'Desfeito',
  handoffNote: 'Desfeito',
}
const MARKS: Record<NonNullable<Saved['mark']>, string> = {
  offShift: 'fora do turno',
  byFamily: 'registrado por familiar',
}

type RecordCardProps = {
  message: Message
  onReplace: (message: Message) => void
}

// O que o agente salvou, com Editar e Desfazer (seção 6).
export default function RecordCard({ message, onReplace }: RecordCardProps) {
  const { patient } = useAppContext()
  const undone = message.resolved === 'undone'
  const undo = useAction(async () => {
    onReplace(await undoSaved(patient.id, message.id))
  })

  return (
    <>
      {message.saved?.map((saved) => {
        const Icon = ICONS[saved.kind]
        return (
          <div key={saved.title + saved.detail} className={styles.record}>
            <span className={styles.recordIcon}>
              <Icon size={18} aria-hidden />
            </span>
            <p className={styles.recordText}>
              <strong>{saved.title}</strong>
              <span>
                {undone
                  ? UNDONE[saved.kind]
                  : [saved.detail, saved.mark && MARKS[saved.mark]]
                      .filter(Boolean)
                      .join(' · ')}
              </span>
            </p>
          </div>
        )
      })}
      {!undone && (
        <div className={styles.recordActions}>
          {message.saved?.some(({ kind }) => kind === 'record') && (
            <Link to={SCREENS.tasks.to} className={`link ${styles.textButton}`}>
              Editar
            </Link>
          )}
          <button
            type="button"
            className={`link ${styles.textButton}`}
            disabled={undo.pending}
            onClick={undo.run}
          >
            Desfazer
          </button>
        </div>
      )}
      <FormError message={undo.error} />
    </>
  )
}
