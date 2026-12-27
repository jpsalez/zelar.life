import { Link } from 'react-router'
import patientStyles from '../patient/Patient.module.css'
import PlanActions from '../plan/PlanActions.tsx'
import ReportContent from './ReportContent.tsx'

// Celular: um relatório ocupa a tela.
export default function ReportPage({ reportId }: { reportId: string }) {
  return (
    <div className={patientStyles.page}>
      <Link to="/relatorio" className={`text-action ${patientStyles.back}`}>
        Voltar aos relatórios
      </Link>
      <ReportContent key={reportId} reportId={reportId} />
      <PlanActions />
    </div>
  )
}
