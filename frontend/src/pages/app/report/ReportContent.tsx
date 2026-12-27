import { useCallback } from 'react'
import { Navigate } from 'react-router'
import { hasCode } from '../../../api/http.ts'
import { getReport } from '../../../api/reports.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useLoad } from '../patient/useLoad.ts'
import { useAppContext } from '../useAppContext.ts'
import ReportView from './ReportView.tsx'

type ReportContentProps = {
  reportId: string
  onChanged?: () => void // o relatório gravado mudou
}

export default function ReportContent({
  reportId,
  onChanged,
}: ReportContentProps) {
  const { patient } = useAppContext()
  // `report: null`: não existe ou não é desta pessoa.
  const load = useCallback(
    () =>
      getReport(reportId).then(
        (report) => ({ report }),
        (error) => {
          if (!hasCode(error, 'not_found')) throw error
          return { report: null }
        },
      ),
    [reportId],
  )
  const { data, setData, failed, reload } = useLoad(load)

  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não deu para carregar o relatório."
        onRetry={reload}
      />
    )
  }
  if (!data) return <StatusMessage kind="loading" message="Carregando…" />
  if (!data.report) {
    return <StatusMessage kind="empty" message="Relatório não encontrado." />
  }
  // Trocado o paciente, o relatório que estava aberto não é dele.
  if (data.report.patientId !== patient.id) {
    return <Navigate to="/relatorio" replace />
  }

  return (
    <ReportView
      report={data.report}
      onChange={(report) => {
        setData({ report })
        onChanged?.()
      }}
    />
  )
}
