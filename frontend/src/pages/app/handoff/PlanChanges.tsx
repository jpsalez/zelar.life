import { Pill } from 'lucide-react'
import type { HandoffChange } from '../../../api/handoff.ts'
import PlanSection from '../plan/PlanSection.tsx'
import styles from './Handoff.module.css'

// O que mudou no plano desde o último turno de quem lê.
export default function PlanChanges({ changes }: { changes: HandoffChange[] }) {
  if (changes.length === 0) return null

  return (
    <PlanSection title="Mudanças no plano">
      {changes.map(({ id, description, medication }) => (
        <li key={id} className={`${styles.item} ${styles.change}`}>
          {medication && <Pill size={18} aria-label="Medicação" />}
          {description}
        </li>
      ))}
    </PlanSection>
  )
}
