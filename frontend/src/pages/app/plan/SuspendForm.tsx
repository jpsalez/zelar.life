import { useState } from 'react'
import type { PlanItemRef } from '../../../api/plan.ts'
import FormError from '../../../components/FormError.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import type { EffectiveChoice } from '../../../utils/date.ts'
import Chips from './Chips.tsx'
import styles from './DialogForm.module.css'
import EffectiveFrom from './EffectiveFrom.tsx'
import Field from './Field.tsx'

type SuspendFormProps = {
  kind: PlanItemRef['kind']
  onSubmit: (reason: string, effective: EffectiveChoice) => Promise<void>
  onCancel: () => void
}

const REASONS = {
  medication: ['Trocada pelo médico', 'Tratamento acabou', 'Reação ao remédio'],
  routine: ['Mudou a rotina', 'Não precisa mais'],
}

// Motivo obrigatório: uma das sugestões ou o que a pessoa escrever.
export default function SuspendForm({
  kind,
  onSubmit,
  onCancel,
}: SuspendFormProps) {
  const [reason, setReason] = useState('')
  const [effective, setEffective] = useState<EffectiveChoice>('now')
  const presets = REASONS[kind]
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    if (!reason.trim()) throw new Error('Escreva o motivo.')
    await onSubmit(reason.trim(), effective)
  })

  return (
    <form className={styles.dialog} onSubmit={handleSubmit}>
      <p className={styles.text}>
        {kind === 'medication' ? 'O remédio sai' : 'A rotina sai'} das tarefas.
        O motivo fica guardado nas mudanças anteriores.
      </p>
      <Chips
        label="Motivo"
        options={presets.map((preset) => ({ value: preset, label: preset }))}
        value={presets.find((preset) => preset === reason) ?? null}
        onChange={setReason}
      />
      <Field label="Escreva o motivo">
        <input
          required
          placeholder="Ex.: o médico trocou por outro remédio"
          value={reason}
          onChange={(event) => setReason(event.target.value)}
        />
      </Field>
      <EffectiveFrom value={effective} onChange={setEffective} />
      <FormError message={error} />
      <div className={styles.actions}>
        <button
          type="button"
          className="button button-secondary"
          onClick={onCancel}
        >
          Cancelar
        </button>
        <button type="submit" className="button" disabled={pending}>
          Suspender
        </button>
      </div>
    </form>
  )
}
