import { useSearchParams } from 'react-router'
import { canReport } from '../../../api/care.ts'
import Segmented from '../../../components/Segmented.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useAppContext } from '../useAppContext.ts'
import NewReport from './NewReport.tsx'
import styles from './Report.module.css'
import ReportHistory from './ReportHistory.tsx'

type View = 'new' | 'history'

export default function ReportsPage() {
  const { patient } = useAppContext()
  // Na URL, para o "voltar" de um relatório cair na lista.
  const [params, setParams] = useSearchParams()
  const view: View = params.has('anteriores') ? 'history' : 'new'

  return (
    <div className={`${patientStyles.page} ${styles.page}`}>
      <PageHead title="Relatório" />
      {canReport(patient) ? (
        <>
          <Segmented<View>
            label="Relatório"
            options={[
              { value: 'new', label: 'Novo' },
              { value: 'history', label: 'Anteriores' },
            ]}
            value={view}
            onChange={(next) =>
              setParams(next === 'history' ? { anteriores: '' } : {}, {
                replace: true,
              })
            }
          />
          {view === 'new' ? <NewReport /> : <ReportHistory />}
        </>
      ) : (
        <StatusMessage
          kind="empty"
          message="Os relatórios são gerados pela família."
        />
      )}
    </div>
  )
}
