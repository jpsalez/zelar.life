import { useCallback, useState } from 'react'
import { CHANGED_MEANWHILE, hasCode } from '../../../api/http.ts'
import { getMemory, saveMemory } from '../../../api/memory.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import PlanSection from '../plan/PlanSection.tsx'
import { useAppContext } from '../useAppContext.ts'
import MemoryForm from './MemoryForm.tsx'
import patientStyles from './Patient.module.css'
import { useLoad } from './useLoad.ts'

// O "jeito" do paciente, que o assistente leva em conta. Só o responsável muda.
export default function MemorySection() {
  const { patient } = useAppContext()
  const load = useCallback(() => getMemory(patient.id), [patient.id])
  const { data, failed, reload } = useLoad(load)
  const [editing, setEditing] = useState(false)
  const [conflicts, setConflicts] = useState(0)
  const title = `Jeito de ${patient.name}`

  async function save(text: string) {
    try {
      await saveMemory(patient.id, { text, version: data?.version ?? 0 })
    } catch (error) {
      if (!hasCode(error, 'conflict')) throw error
      await reload()
      return setConflicts((count) => count + 1)
    }
    await reload()
    setEditing(false)
  }

  return (
    <PlanSection
      title={title}
      action={
        patient.role === 'responsible' &&
        data && (
          <button
            type="button"
            className={patientStyles.textButton}
            aria-label={`Editar ${title.toLowerCase()}`}
            onClick={() => {
              setConflicts(0)
              setEditing(true)
            }}
          >
            Editar
          </button>
        )
      }
    >
      <li className={patientStyles.value}>
        {failed && (
          <StatusMessage
            kind="error"
            message="Não deu para carregar."
            onRetry={reload}
          />
        )}
        {!failed && (
          <p className={patientStyles.memory}>
            {data ? data.text || 'Nada anotado.' : 'Carregando…'}
          </p>
        )}
      </li>
      <Sheet
        open={editing}
        size="form"
        title={title}
        onClose={() => setEditing(false)}
      >
        <InlineNotice message={conflicts ? CHANGED_MEANWHILE : ''} />
        {editing && data && (
          <MemoryForm key={conflicts} memory={data} onSave={save} />
        )}
      </Sheet>
    </PlanSection>
  )
}
