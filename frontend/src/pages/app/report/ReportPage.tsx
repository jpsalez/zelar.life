import { useCallback } from 'react'
import { Link, Navigate, useParams } from 'react-router'
import { canReport } from '../../../api/care.ts'
import { hasCode } from '../../../api/http.ts'
import { getReport } from '../../../api/reports.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Report.module.css'
import ReportView from './ReportView.tsx'

function ReportContent({ reportId }: { reportId: string }) {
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
      onChange={(report) => setData({ report })}
    />
  )
}

export default function ReportPage() {
  const { patient } = useAppContext()
  const { reportId = '' } = useParams()

  return (
    <div className={`${patientStyles.page} ${styles.page}`}>
      <Link
        to="/relatorio?anteriores"
        className={`link ${patientStyles.textButton} ${patientStyles.back}`}
      >
        Voltar aos relatórios
      </Link>
      {canReport(patient) ? (
        <ReportContent key={reportId} reportId={reportId} />
      ) : (
        <StatusMessage
          kind="empty"
          message="Os relatórios são gerados pela família."
        />
      )}
    </div>
  )
}
