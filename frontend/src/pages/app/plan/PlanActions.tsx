import { Plus } from 'lucide-react'
import TalkButton from '../assistant/TalkButton.tsx'
import { useAppContext } from '../useAppContext.ts'
import PrescriptionButton from './PrescriptionButton.tsx'
import styles from './PlanActions.module.css'

type PlanActionsProps = {
  // Sem botão, a barra fica só com o "Falar"; sem ele também, some, mas o
  // `data-plan-actions` segue na tela.
  addLabel?: string
  onAdd?: () => void
  // Só na aba Remédios.
  onPhoto?: (photo: File) => void
}

// Celular e tablet: as ações da tela na barra fixa de baixo. No computador elas
// ficam no cabeçalho.
export default function PlanActions({
  addLabel,
  onAdd,
  onPhoto,
}: PlanActionsProps) {
  const { patient } = useAppContext()
  if (!addLabel && patient.assistantOff) {
    return <span data-plan-actions hidden />
  }

  return (
    <div className={styles.bar} data-plan-actions>
      {addLabel && (
        <button type="button" className="button" onClick={onAdd}>
          <Plus size={20} aria-hidden />
          {addLabel}
        </button>
      )}
      {onPhoto && (
        <PrescriptionButton
          className="button button-secondary"
          onFile={onPhoto}
        />
      )}
      <TalkButton place="bar" />
    </div>
  )
}
