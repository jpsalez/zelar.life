import { useCallback } from 'react'
import { useNavigate } from 'react-router'
import { listReports, type ReportSummary } from '../../../api/reports.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { formatMoment, isPast } from '../../../utils/date.ts'
import { useLoad } from '../patient/useLoad.ts'
import PlanRow from '../plan/PlanRow.tsx'
import { useAppContext } from '../useAppContext.ts'
import { formatPeriod, typeLabel } from './labels.ts'
import styles from './Report.module.css'

// Uma palavra sobre a situação: link ativo ou conferido.
function status({ reviewedAt, linkExpiresAt }: ReportSummary) {
  if (linkExpiresAt && !isPast(linkExpiresAt)) {
    return ' · Link ativo'
  }
  return reviewedAt ? ' · Conferido' : ''
}

export default function ReportHistory() {
  const { patient } = useAppContext()
  const navigate = useNavigate()
  const load = useCallback(() => listReports(patient.id), [patient.id])
  const { data, failed, reload } = useLoad(load)

  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não deu para carregar os relatórios."
        onRetry={reload}
      />
    )
  }
  if (!data) return <StatusMessage kind="loading" message="Carregando…" />
  if (data.length === 0) {
    return <StatusMessage kind="empty" message="Nenhum relatório ainda." />
  }

  return (
    <ul className={styles.rows}>
      {data.map((report) => (
        <PlanRow
          key={report.id}
          title={typeLabel(report.type)}
          lines={[
            `${formatPeriod(report.from, report.to)}${status(report)}`,
            `${report.generatedBy} · ${formatMoment(report.generatedAt)}`,
          ]}
          onOpen={() => navigate(`/relatorio/${report.id}`)}
        />
      ))}
    </ul>
  )
}
