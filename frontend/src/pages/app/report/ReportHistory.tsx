import { ChevronRight } from 'lucide-react'
import { useCallback, useEffect, useEffectEvent } from 'react'
import { Link } from 'react-router'
import { listReports, type ReportSummary } from '../../../api/reports.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { formatInstant, isPast } from '../../../utils/date.ts'
import { useLoad } from '../patient/useLoad.ts'
import { useAppContext } from '../useAppContext.ts'
import { formatPeriod, typeLabel } from './labels.ts'
import styles from './Report.module.css'

function status({ reviewedAt, linkExpiresAt }: ReportSummary) {
  if (linkExpiresAt && !isPast(linkExpiresAt)) {
    const day = formatInstant(linkExpiresAt, {
      day: 'numeric',
      month: 'long',
    })
    return `link até ${day}`
  }
  return reviewedAt ? 'conferido' : 'falta conferir'
}

type ReportHistoryProps = {
  openId?: string // o aberto ao lado, no computador
  version?: number // quando sobe, a lista se atualiza sem sair da tela
}

export default function ReportHistory({
  openId,
  version = 0,
}: ReportHistoryProps) {
  const { patient } = useAppContext()
  const load = useCallback(() => listReports(patient.id), [patient.id])
  const { data, failed, reload } = useLoad(load)

  const refresh = useEffectEvent(reload)
  useEffect(() => {
    if (version > 0) void refresh()
  }, [version])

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
    <ul className={`card ${styles.list}`}>
      {data.map((report) => (
        <li key={report.id}>
          <Link
            to={`/relatorio/${report.id}`}
            aria-current={report.id === openId || undefined}
          >
            <span>
              <strong>{typeLabel(report.type)}</strong>
              <small className={report.reviewedAt ? '' : styles.pending}>
                {formatPeriod(report.from, report.to)}, {status(report)}
              </small>
            </span>
            <ChevronRight size={20} aria-hidden />
          </Link>
        </li>
      ))}
    </ul>
  )
}
