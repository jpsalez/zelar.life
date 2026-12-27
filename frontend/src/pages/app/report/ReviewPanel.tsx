import { TriangleAlert } from 'lucide-react'
import { confirmReview } from '../../../api/reports.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { formatMoment } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import styles from './Report.module.css'
import ReportDelivery, { type DeliveryProps } from './ReportDelivery.tsx'
import { useSave } from './useSave.ts'

type ReviewPanelProps = DeliveryProps & { onReviewed: () => void }

// "Li e conferi" e, depois dele, o link e o PDF.
export default function ReviewPanel({
  stale,
  onReviewed,
  ...delivery
}: ReviewPanelProps) {
  const { report, onSave, onClearStale } = delivery
  const { conflict, save } = useSave(onSave)
  const review = useAction(async () => {
    onClearStale()
    if (await save(() => confirmReview(report))) onReviewed()
  })

  if (report.reviewedAt) {
    return (
      <section className={`card ${styles.sheet} ${styles.panel}`}>
        <InlineNotice message={conflict || stale} />
        <p>
          Conferido por {report.reviewedBy}, {formatMoment(report.reviewedAt)}
        </p>
        <ReportDelivery {...delivery} />
      </section>
    )
  }

  return (
    <section className={`${styles.review} ${styles.panel}`}>
      <InlineNotice message={conflict || stale} />
      <div className={styles.reviewText}>
        <h2>
          <TriangleAlert size={22} aria-hidden />
          {report.withoutAi ? 'Falta conferir' : 'Feito por IA'}
        </h2>
        <p className={patientStyles.soft}>
          Leia antes de mandar. O link e o PDF aparecem depois.
        </p>
      </div>
      <FormError message={review.error} />
      <button
        type="button"
        className="button"
        disabled={review.pending}
        onClick={review.run}
      >
        Li e conferi
      </button>
    </section>
  )
}
