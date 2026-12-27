import { useState } from 'react'
import { conflictOf } from '../../../api/http.ts'
import type { Supply, SupplyDraft } from '../../../api/supplies.ts'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import CheckRow from '../patient/CheckRow.tsx'
import Field from '../plan/Field.tsx'
import formStyles from '../plan/PlanForm.module.css'

type SupplyFormProps = {
  supply?: Supply // o item em edição; sem ele, é um item novo
  onSave: (draft: SupplyDraft, editing?: Supply) => Promise<void>
}

const draftOf = (supply?: Supply) => ({
  title: supply?.title ?? '',
  quantity: supply?.quantity ?? '',
  notes: supply?.notes ?? '',
  urgent: supply?.urgent ?? false,
})

export default function SupplyForm({ supply, onSave }: SupplyFormProps) {
  const [editing, setEditing] = useState(supply)
  const [draft, setDraft] = useState(() => draftOf(supply))
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    try {
      await onSave(draft, editing)
    } catch (caught) {
      // Outra pessoa mudou o item: o formulário passa a mostrar como ficou.
      const current = conflictOf<Supply>(caught)?.current
      if (current) {
        setEditing(current)
        setDraft(draftOf(current))
      }
      throw caught
    }
  })
  const text = (name: 'title' | 'quantity' | 'notes') => ({
    value: draft[name],
    onChange: (event: { target: { value: string } }) =>
      setDraft({ ...draft, [name]: event.target.value }),
  })

  return (
    <form className={formStyles.form} onSubmit={handleSubmit}>
      <div className={formStyles.fields}>
        <Field label="Nome">
          <input
            required
            maxLength={80}
            placeholder="Ex.: Fralda geriátrica"
            {...text('title')}
          />
        </Field>
        <Field label="Quantidade (opcional)">
          <input
            maxLength={40}
            placeholder="Ex.: 2 pacotes"
            {...text('quantity')}
          />
        </Field>
        <Field label="Observação (opcional)">
          <input maxLength={500} {...text('notes')} />
        </Field>
        <CheckRow
          title="É urgente"
          text="A equipe recebe um aviso"
          checked={draft.urgent}
          onChange={(urgent) => setDraft({ ...draft, urgent })}
        />
      </div>
      <div className={formStyles.footer}>
        <FormError message={error} />
        <button type="submit" className="button" disabled={pending}>
          {supply ? 'Salvar' : 'Adicionar'}
        </button>
      </div>
    </form>
  )
}
