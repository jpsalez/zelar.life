import { Plus } from 'lucide-react'
import PrescriptionButton from './PrescriptionButton.tsx'
import styles from './PlanActions.module.css'

type PlanActionsProps = {
  // Sem botão (Histórico, Cuidados, Contatos), a barra some, mas a próxima
  // tarefa também não volta: o `data-plan-actions` segue na tela.
  addLabel?: string
  onAdd: () => void
  // Só na aba Medicações.
  onPhoto?: (photo: File) => void
}

// Celular e tablet: as ações do responsável na barra fixa de baixo. No
// computador elas ficam no cabeçalho e no pé da lista.
export default function PlanActions({
  addLabel,
  onAdd,
  onPhoto,
}: PlanActionsProps) {
  if (!addLabel) return <span data-plan-actions hidden />

  return (
    <div className={styles.bar} data-plan-actions>
      <button type="button" className={`button ${styles.add}`} onClick={onAdd}>
        <Plus size={22} aria-hidden />
        {addLabel}
      </button>
      {onPhoto && (
        <PrescriptionButton
          className={`button button-secondary ${styles.photo}`}
          onFile={onPhoto}
        />
      )}
    </div>
  )
}
