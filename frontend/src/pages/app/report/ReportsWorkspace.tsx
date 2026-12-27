import { useState } from 'react'
import { useNavigate } from 'react-router'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import workspace from '../Workspace.module.css'
import { NEW_LABEL, TITLE } from './labels.ts'
import NewReport from './NewReport.tsx'
import ReportContent from './ReportContent.tsx'
import styles from './Report.module.css'
import ReportHistory from './ReportHistory.tsx'

// Computador: a lista e, ao lado, o relatório aberto ou o formulário do novo.
export default function ReportsWorkspace({ reportId }: { reportId?: string }) {
  const navigate = useNavigate()
  // Sobe quando um relatório entra na lista ou muda de situação.
  const [version, setVersion] = useState(0)
  const refreshList = () => setVersion((current) => current + 1)

  return (
    <div className={patientStyles.page}>
      <PageHead
        title={TITLE}
        addLabel={reportId ? NEW_LABEL : undefined}
        onAdd={() => navigate('/relatorio')}
      />
      <div className={workspace.workspace}>
        <div className={workspace.list}>
          <h2 className={`label ${styles.listTitle}`}>Já gerados</h2>
          <ReportHistory version={version} openId={reportId} />
        </div>
        {reportId ? (
          <section
            key={reportId}
            className={workspace.detail}
            aria-label="Relatório aberto"
          >
            <ReportContent reportId={reportId} onChanged={refreshList} />
          </section>
        ) : (
          <section
            key="new"
            className={workspace.detail}
            aria-label={NEW_LABEL}
          >
            <h2 className={workspace.title}>{NEW_LABEL}</h2>
            <NewReport onSaved={refreshList} />
          </section>
        )}
      </div>
    </div>
  )
}
