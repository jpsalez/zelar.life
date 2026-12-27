import { useCallback, useState } from 'react'
import {
  addFact,
  type Fact,
  listFacts,
  updateFact,
} from '../../../api/facts.ts'
import { CHANGED_MEANWHILE, hasCode } from '../../../api/http.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAppContext } from '../useAppContext.ts'
import FactForm from './FactForm.tsx'
import FactRow from './FactRow.tsx'
import FileCard from './FileCard.tsx'
import styles from './File.module.css'
import { useLoad } from './useLoad.ts'

// O que a equipe contou sobre o paciente e o assistente leva em conta.
export default function FactsSection() {
  const { patient } = useAppContext()
  const load = useCallback(() => listFacts(patient.id), [patient.id])
  const { data, setData, failed, reload } = useLoad(load)
  // 'new': o que está sendo adicionado.
  const [editing, setEditing] = useState<Fact | 'new' | null>(null)
  const [conflicts, setConflicts] = useState(0)
  const fact = editing === 'new' ? null : editing

  function open(next: Fact | 'new' | null) {
    setConflicts(0)
    setEditing(next)
  }

  async function save(text: string) {
    try {
      if (fact) await updateFact(patient.id, { ...fact, text })
      else await addFact(patient.id, text)
    } catch (error) {
      if (!hasCode(error, 'conflict')) throw error
      // O formulário recomeça com o que está gravado agora.
      const current = await listFacts(patient.id)
      setData(current)
      setEditing(current.find(({ id }) => id === fact?.id) ?? null)
      return setConflicts((count) => count + 1)
    }
    await reload()
    setEditing(null)
  }

  return (
    <FileCard
      title="O que o Zelar sabe"
      action={
        data && (
          <button
            type="button"
            className="text-action"
            aria-label="Adicionar ao que o Zelar sabe"
            onClick={() => open('new')}
          >
            Adicionar
          </button>
        )
      }
    >
      {failed && (
        <StatusMessage
          kind="error"
          message="Não deu para carregar."
          onRetry={reload}
        />
      )}
      {!failed && !data && <p className={styles.memory}>Carregando…</p>}
      {!failed && data?.length === 0 && (
        <p className={styles.memory}>
          Ainda não aprendi nada sobre {patient.name}. Conte ao assistente.
        </p>
      )}
      {!failed && data && data.length > 0 && (
        <ul className={styles.rows}>
          {data.map((item) => (
            <FactRow
              key={item.id}
              fact={item}
              onEdit={() => open(item)}
              onDeleted={reload}
            />
          ))}
        </ul>
      )}
      <Sheet
        open={editing !== null}
        size="form"
        title={fact ? 'Editar' : 'O que o Zelar deve saber'}
        onClose={() => open(null)}
      >
        <InlineNotice message={conflicts ? CHANGED_MEANWHILE : ''} />
        {editing && (
          <FactForm
            key={conflicts}
            text={fact?.text ?? ''}
            patientName={patient.name}
            onSave={save}
          />
        )}
      </Sheet>
    </FileCard>
  )
}
