import { TriangleAlert } from 'lucide-react'
import { useState } from 'react'
import type { Handoff } from '../../../api/handoff.ts'
import { formatClock } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import styles from './Handoff.module.css'
import PlanChanges from './PlanChanges.tsx'
import SentObservations from './SentObservations.tsx'

type HandoffContentProps = {
  handoff: Handoff
  received?: boolean // quem lê é quem recebe
}

// Uma passagem para ler: a que se recebe ou uma anterior.
export default function HandoffContent({
  handoff,
  received = false,
}: HandoffContentProps) {
  const [showOriginal, setShowOriginal] = useState(false)
  const { note, summary, originalSummary, summaryEditedBy, pending } = handoff
  const observed = Boolean(
    note || handoff.audios?.length || handoff.notes?.length,
  )

  return (
    <div className={`${styles.stack} ${styles.document}`}>
      {handoff.closedBySystem && (
        <p className={patientStyles.soft}>
          Turno encerrado sozinho. Passagem montada pelo sistema.
        </p>
      )}
      {/* Primeiro: é o que quem saiu quis dizer. */}
      {observed && (
        <section className={`card ${styles.stack}`}>
          <h2 className={styles.cardTitle}>Observações</h2>
          <SentObservations handoff={handoff} />
          {note && <p className={styles.text}>{note}</p>}
        </section>
      )}
      <section className={`card ${styles.stack}`}>
        <h2 className={styles.cardTitle}>
          {received ? 'Ficou para você' : 'Pendências'}
        </h2>
        <ul className={styles.list}>
          {pending.length === 0 && (
            <li className={styles.item}>Nada ficou pendente.</li>
          )}
          {pending.map(({ id, title, dueAt, kind, decision }) => (
            <li key={id} className={styles.item}>
              <p className={styles.itemTitle}>{title}</p>
              {kind === 'task' && (
                <p className={patientStyles.soft}>
                  Era para {formatClock(new Date(dueAt))}
                </p>
              )}
              {decision?.decision === 'wontDo' && (
                <p className={styles.warning}>
                  <TriangleAlert size={16} aria-hidden />
                  Não será feito: {decision.reason}
                </p>
              )}
            </li>
          ))}
        </ul>
      </section>
      <section className={`card ${styles.stack}`}>
        <h2 className={styles.cardTitle}>Como foi o dia</h2>
        <p className={styles.text}>{summary || 'Sem resumo.'}</p>
        {summaryEditedBy && (
          <p className={patientStyles.soft}>Editado por {summaryEditedBy}</p>
        )}
        {summaryEditedBy && originalSummary !== undefined && (
          <>
            <button
              type="button"
              className={`text-action ${styles.end}`}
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
      </section>
      <PlanChanges changes={handoff.planChanges} />
      {handoff.upcoming.length > 0 && (
        <section className={`card ${styles.stack}`}>
          <h2 className="label">Próximos</h2>
          <ul className={styles.list}>
            {handoff.upcoming.map(({ time, title }) => (
              <li key={`${time}${title}`} className={styles.item}>
                {time} {title}
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
