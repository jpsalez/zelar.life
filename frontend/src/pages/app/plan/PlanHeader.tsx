import { Plus } from 'lucide-react'
import type { Ref } from 'react'
import Segmented from '../../../components/Segmented.tsx'
import type { Option } from '../../../utils/radio.ts'
import styles from './PlanHeader.module.css'

type PlanHeaderProps<T extends string> = {
  title?: string
  tabs: Option<T>[]
  tab: T
  onTab: (tab: T) => void
  // O botão de adicionar; só o responsável tem. No celular fica na barra de baixo.
  addLabel?: string
  onAdd: () => void
  tabRef: Ref<HTMLButtonElement>
}

// Cabeçalho fixo: título e botão (computador) e as abas.
export default function PlanHeader<T extends string>({
  title = 'Plano de cuidados',
  tabs,
  tab,
  onTab,
  addLabel,
  onAdd,
  tabRef,
}: PlanHeaderProps<T>) {
  return (
    <header className={styles.head}>
      <div className={styles.line}>
        <h1 className={styles.title}>{title}</h1>
        {addLabel && (
          <button
            type="button"
            className={`button ${styles.add}`}
            onClick={onAdd}
          >
            <Plus size={22} aria-hidden />
            {addLabel}
          </button>
        )}
      </div>
      <Segmented
        label={`Abas: ${title}`}
        options={tabs}
        value={tab}
        onChange={onTab}
        selectedRef={tabRef}
      />
    </header>
  )
}
