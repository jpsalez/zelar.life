import { Plus } from 'lucide-react'
import type { ReactNode } from 'react'
import TalkButton from '../assistant/TalkButton.tsx'
import styles from './PlanHeader.module.css'
import PrescriptionButton from './PrescriptionButton.tsx'

type PlanHeaderProps = {
  // Só o responsável adiciona; a foto, só na aba de remédios.
  onAdd?: () => void
  onPhoto?: (photo: File) => void
  children: ReactNode // as abas
}

// Título, abas e ações no computador; no celular as ações ficam na barra de baixo.
export default function PlanHeader({
  onAdd,
  onPhoto,
  children,
}: PlanHeaderProps) {
  return (
    <header className={styles.head}>
      <h1 className={styles.title}>Plano de cuidados</h1>
      <div className={styles.tabs}>{children}</div>
      <TalkButton place="head" />
      {onPhoto && (
        <PrescriptionButton
          className="button button-secondary"
          onFile={onPhoto}
        />
      )}
      {onAdd && (
        <button type="button" className="button" onClick={onAdd}>
          <Plus size={20} aria-hidden />
          Adicionar
        </button>
      )}
    </header>
  )
}
