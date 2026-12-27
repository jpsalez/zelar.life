import type { HistoryEntry } from '../../../api/plan.ts'
import FormError from '../../../components/FormError.tsx'
import { formatMoment } from '../../../utils/date.ts'
import PlanMessage from './PlanMessage.tsx'
import styles from './PlanText.module.css'

type PlanHistoryProps = {
  history: HistoryEntry[]
  // Há mais antigas: o botão as busca.
  onMore?: () => void
  pending: boolean
  error: string
}

export default function PlanHistory({
  history,
  onMore,
  pending,
  error,
}: PlanHistoryProps) {
  if (history.length === 0) {
    return <PlanMessage title="Nenhuma alteração ainda." />
  }

  return (
    <ul className={styles.list}>
      {history.map(({ id, what, by, at, before, after, reason }) => (
        <li key={id} className={styles.item}>
          <div>
            <p className={styles.title}>{what}</p>
            <p className={styles.line}>
              {by}, {formatMoment(at)}
            </p>
            {(before || after || reason) && (
              <p className={styles.line}>
                {[
                  before && `Antes: ${before}`,
                  after && (before ? `Depois: ${after}` : after),
                  reason && `Motivo: ${reason}`,
                ]
                  .filter(Boolean)
                  .join('. ')}
              </p>
            )}
          </div>
        </li>
      ))}
      {onMore && (
        <li className={styles.item}>
          <button
            type="button"
            className="button button-secondary"
            disabled={pending}
            onClick={onMore}
          >
            Ver mais
          </button>
          <FormError message={error} />
        </li>
      )}
    </ul>
  )
}
