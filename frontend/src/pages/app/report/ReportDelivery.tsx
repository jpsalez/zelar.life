import { Download } from 'lucide-react'
import { hasCode } from '../../../api/http.ts'
import { downloadPdf, type Report } from '../../../api/reports.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { saveFile } from '../../../utils/saveFile.ts'
import patientStyles from '../patient/Patient.module.css'
import type { SaveReport } from './ReportView.tsx'
import ShareLink from './ShareLink.tsx'

export type DeliveryProps = {
  report: Report
  onSave: SaveReport
  stale: string // por que a tela mudou sozinha
  // Busca o relatório de novo e diz por que a tela mudou.
  onStale: (reason: string) => Promise<void>
  onClearStale: () => void
}

// O link e o PDF de um relatório conferido.
export default function ReportDelivery({
  report,
  onSave,
  onStale,
  onClearStale,
}: Omit<DeliveryProps, 'stale'>) {
  const download = useAction(async () => {
    onClearStale()
    try {
      const { blob, name } = await downloadPdf(report.id)
      await saveFile(blob, name ?? 'relatorio.pdf')
    } catch (error) {
      if (!hasCode(error, 'review_required')) throw error
      await onStale((error as Error).message)
    }
  })

  return (
    <>
      <p className={patientStyles.soft}>
        Este relatório tem dados de saúde. Envie só a quem deve ver.
        {report.noteIds.length > 0 &&
          ' Inclui assuntos delicados com nome de quem escreveu.'}
      </p>
      <ShareLink report={report} onSave={onSave} onStale={onStale} />
      <button
        type="button"
        className="button button-secondary"
        disabled={download.pending}
        onClick={download.run}
      >
        <Download size={20} aria-hidden />
        Baixar PDF
      </button>
      <FormError message={download.error} />
    </>
  )
}
