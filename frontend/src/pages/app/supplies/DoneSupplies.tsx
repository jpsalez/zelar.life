import type { Supply } from '../../../api/supplies.ts'
import { formatMoment } from '../../../utils/date.ts'
import PlanSection from '../plan/PlanSection.tsx'
import { useAppContext } from '../useAppContext.ts'
import styles from './Supplies.module.css'
import { whoOf } from './who.ts'

// O que chegou nos últimos 7 dias, recolhido no fim da lista.
export default function DoneSupplies({ supplies }: { supplies: Supply[] }) {
  const { patient, user } = useAppContext()
  if (supplies.length === 0) return null

  return (
    <PlanSection title="Concluídos" count={supplies.length} collapsible>
      {supplies.map(({ id, title, doneBy }) => (
        <li key={id} className={styles.done}>
          <span>{title}</span>
          {doneBy && (
            <span className={styles.line}>
              Chegou · {whoOf(doneBy, user.id)} ·{' '}
              {formatMoment(doneBy.at, patient.timeZone)}
            </span>
          )}
        </li>
      ))}
    </PlanSection>
  )
}
