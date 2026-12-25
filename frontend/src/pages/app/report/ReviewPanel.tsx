import { Download } from 'lucide-react'
import { useState } from 'react'
import { hasCode } from '../../../api/http.ts'
import { confirmReview, downloadPdf, getReport } from '../../../api/reports.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { formatMoment } from '../../../utils/date.ts'
import { saveFile } from '../../../utils/saveFile.ts'
import CheckRow from '../patient/CheckRow.tsx'
import patientStyles from '../patient/Patient.module.css'
import styles from './Report.module.css'
import type { EditingProps } from './ReportView.tsx'
import ShareLink from './ShareLink.tsx'
import { useSave } from './useSave.ts'

// "Li e conferi" e, depois dele, o PDF e o link.
export default function ReviewPanel({ report, onSave }: EditingProps) {
  const { conflict, save } = useSave(onSave)
  // Por que a tela mudou sozinha: a conferência ou o link caiu em outro lugar.
  const [stale, setStale] = useState('')

  async function showSaved(reason: string) {
    await onSave(() => getReport(report.id))
    setStale(reason)
  }

  const review = useAction(async () => {
    setStale('')
    await save(() => confirmReview(report))
  })
  const download = useAction(async () => {
    setStale('')
    try {
      const { blob, name } = await downloadPdf(report.id)
      saveFile(blob, name ?? 'relatorio.pdf')
    } catch (error) {
      if (!hasCode(error, 'review_required')) throw error
      await showSaved((error as Error).message)
    }
  })
  const reviewed = Boolean(report.reviewedAt)

  return (
    <section className={styles.sheet}>
      <InlineNotice message={conflict || stale} />
      <CheckRow
        title="Li e conferi"
        text={
          report.reviewedAt
            ? `${report.reviewedBy}, ${formatMoment(report.reviewedAt)}`
            : 'Marque Li e conferi para baixar.'
        }
        checked={reviewed}
        disabled={reviewed || review.pending}
        onChange={() => review.run()}
      />
      <FormError message={review.error} />
      {reviewed && (
        <p className={patientStyles.soft}>
          Este relatório tem dados de saúde. Envie só a quem deve ver.
          {report.noteIds.length > 0 &&
            ' Inclui assuntos delicados com nome de quem escreveu.'}
        </p>
      )}
      <button
        type="button"
        className="button"
        disabled={!reviewed || download.pending}
        onClick={download.run}
      >
        <Download size={20} aria-hidden />
        Baixar PDF
      </button>
      <FormError message={download.error} />
      {reviewed && (
        <ShareLink report={report} onSave={onSave} onStale={showSaved} />
      )}
    </section>
  )
}
