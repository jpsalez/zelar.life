import { useState } from 'react'
import Sheet from '../../../components/Sheet.tsx'
import PageHead from '../patient/PageHead.tsx'
import patientStyles from '../patient/Patient.module.css'
import PlanActions from '../plan/PlanActions.tsx'
import { NEW_LABEL, TITLE } from './labels.ts'
import NewReport from './NewReport.tsx'
import ReportHistory from './ReportHistory.tsx'

// Celular: a lista, e o novo relatório numa folha.
export default function ReportsList() {
  const [creating, setCreating] = useState(false)
  // Fechar a folha busca a lista de novo: um relatório pode ter sido gravado.
  const [version, setVersion] = useState(0)

  return (
    <div className={patientStyles.page}>
      <PageHead title={TITLE} />
      <ReportHistory key={version} />
      <PlanActions addLabel={NEW_LABEL} onAdd={() => setCreating(true)} />
      <Sheet
        open={creating}
        title={NEW_LABEL}
        onClose={() => {
          setCreating(false)
          setVersion(version + 1)
        }}
      >
        {creating && <NewReport />}
      </Sheet>
    </div>
  )
}
