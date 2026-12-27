import { Plus } from 'lucide-react'
import type { ReactNode } from 'react'
import { undoPatientDeletion } from '../../../api/patient.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import TalkButton from '../assistant/TalkButton.tsx'
import { useAppContext } from '../useAppContext.ts'
import { formatDay } from './format.ts'
import styles from './Patient.module.css'

type PageHeadProps = {
  title: string
  // No computador o botão fica aqui; no celular, na barra de baixo.
  addLabel?: string
  onAdd?: () => void
  children?: ReactNode // computador: abas e outras ações, na linha do título
  talk?: boolean // falso quando o título fica escondido
}

// Título da tela e, se pediram a exclusão, o aviso com "Desfazer".
export default function PageHead({
  title,
  addLabel,
  onAdd,
  children,
  talk = true,
}: PageHeadProps) {
  const { patient } = useAppContext()
  const undo = useAction(() => undoPatientDeletion(patient.id))

  return (
    <>
      <header className={styles.head}>
        <h1>{title}</h1>
        {children}
        <div className={styles.actions}>
          {talk && <TalkButton place="head" />}
          {addLabel && (
            <button
              type="button"
              className={`button ${styles.add}`}
              onClick={onAdd}
            >
              <Plus size={20} aria-hidden />
              {addLabel}
            </button>
          )}
        </div>
      </header>
      {patient.deleteAt && (
        <div className={styles.banner} role="status">
          <p>
            {patient.name} será apagado em {formatDay(patient.deleteAt)}.
          </p>
          {patient.role === 'responsible' && (
            <button
              type="button"
              className="button button-secondary"
              disabled={undo.pending}
              onClick={undo.run}
            >
              Desfazer
            </button>
          )}
          <FormError message={undo.error} />
        </div>
      )}
    </>
  )
}
