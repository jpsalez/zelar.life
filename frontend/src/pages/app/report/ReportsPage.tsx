import { useParams } from 'react-router'
import { canReport } from '../../../api/care.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import PlanActions from '../plan/PlanActions.tsx'
import { useAppContext } from '../useAppContext.ts'
import { TITLE } from './labels.ts'
import ReportPage from './ReportPage.tsx'
import ReportsList from './ReportsList.tsx'
import ReportsWorkspace from './ReportsWorkspace.tsx'

export default function ReportsPage() {
  const { patient } = useAppContext()
  const { reportId } = useParams()
  const isDesktop = useIsDesktop()

  if (reportId && !isDesktop) return <ReportPage reportId={reportId} />
  if (!canReport(patient)) {
    return (
      <div className={patientStyles.page}>
        <PageHead title={TITLE} />
        <StatusMessage
          kind="empty"
          message="Os relatórios são gerados pela família."
        />
        <PlanActions />
      </div>
    )
  }
  if (isDesktop) return <ReportsWorkspace reportId={reportId} />
  return <ReportsList />
}
