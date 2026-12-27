import { Check } from 'lucide-react'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { formatClock } from '../../../utils/date.ts'
import { formatPeriod, typeLabel } from './labels.ts'
import styles from './Report.module.css'
import ReportDelivery, { type DeliveryProps } from './ReportDelivery.tsx'

type ReportReadyProps = DeliveryProps & { onRead: () => void }

// Só depois de o servidor devolver o relatório como conferido.
export default function ReportReady({
  stale,
  onRead,
  ...delivery
}: ReportReadyProps) {
  const { report } = delivery
  const isDesktop = useIsDesktop()

  return (
    <div className={styles.ready}>
      <header className={styles.readyHead}>
        <Check size={44} aria-hidden />
        <h1 aria-level={isDesktop ? 2 : 1}>Relatório pronto.</h1>
        {report.reviewedAt && (
          <p>
            Conferido por {report.reviewedBy} às{' '}
            {formatClock(new Date(report.reviewedAt))}
          </p>
        )}
      </header>
      <dl className={`card ${styles.summary}`}>
        <div>
          <dt>Tipo</dt>
          <dd>{typeLabel(report.type)}</dd>
        </div>
        <div>
          <dt>Período</dt>
          <dd>{formatPeriod(report.from, report.to)}</dd>
        </div>
      </dl>
      <InlineNotice message={stale} />
      <ReportDelivery {...delivery} />
      <button
        type="button"
        className="button button-secondary"
        onClick={onRead}
      >
        Ver o relatório
      </button>
    </div>
  )
}
