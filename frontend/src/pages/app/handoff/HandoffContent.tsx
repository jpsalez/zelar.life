import { TriangleAlert } from 'lucide-react'
import { useState } from 'react'
import type { Handoff } from '../../../api/handoff.ts'
import { formatClock } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import PlanSection from '../plan/PlanSection.tsx'
import styles from './Handoff.module.css'
import PlanChanges from './PlanChanges.tsx'

// Uma passagem para ler: a que se recebe ou uma anterior.
export default function HandoffContent({ handoff }: { handoff: Handoff }) {
  const [showOriginal, setShowOriginal] = useState(false)
  const { note, summary, originalSummary, summaryEditedBy, pending } = handoff

  return (
    <div>
      {handoff.closedBySystem && (
        <p className={patientStyles.soft}>
          Turno encerrado sozinho. Passagem montada pelo sistema.
        </p>
      )}
      {note && (
        <>
          <h2 className="label">Recado</h2>
          <p className={styles.note}>{note}</p>
        </>
      )}
      <PlanChanges changes={handoff.planChanges} />
      <h2 className={`label ${styles.title}`}>Resumo do turno</h2>
      <p className={styles.text}>{summary || 'Sem resumo.'}</p>
      {summaryEditedBy && (
        <p className={patientStyles.soft}>Editado por {summaryEditedBy}</p>
      )}
      {summaryEditedBy && originalSummary !== undefined && (
        <>
          <button
            type="button"
            className={patientStyles.textButton}
            aria-expanded={showOriginal}
            onClick={() => setShowOriginal(!showOriginal)}
          >
            Ver o resumo original
          </button>
          {showOriginal && (
            <p className={styles.note}>{originalSummary || 'Sem resumo.'}</p>
          )}
        </>
      )}
      <PlanSection title="Pendências">
        {pending.length === 0 && (
          <li className={styles.item}>Nada ficou pendente.</li>
        )}
        {pending.map(({ id, title, dueAt, kind, decision }) => (
          <li key={id} className={styles.item}>
            <p>
              {kind === 'task' && `${formatClock(new Date(dueAt))} `}
              {title}
            </p>
            {decision?.decision === 'wontDo' && (
              <p className={styles.warning}>
                <TriangleAlert size={16} aria-hidden />
                Não será feito: {decision.reason}
              </p>
            )}
          </li>
        ))}
      </PlanSection>
      {handoff.upcoming.length > 0 && (
        <PlanSection title="Próximos">
          {handoff.upcoming.map(({ time, title }) => (
            <li key={`${time}${title}`} className={styles.item}>
              {time} {title}
            </li>
          ))}
        </PlanSection>
      )}
    </div>
  )
}
