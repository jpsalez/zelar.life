import { useState } from 'react'
import type { Routine, RoutineInput, RoutineType } from '../../../api/plan.ts'
import Segmented from '../../../components/Segmented.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import type { EffectiveChoice } from '../../../utils/date.ts'
import {
  describeRoutine,
  ROUTINE_TYPE_LABELS,
} from '../../../utils/planText.ts'
import DaysFields from './DaysFields.tsx'
import EffectiveFrom from './EffectiveFrom.tsx'
import Field from './Field.tsx'
import FormFooter from './FormFooter.tsx'
import FormSection from './FormSection.tsx'
import styles from './PlanForm.module.css'
import {
  type RoutineDraft,
  toDraft,
  toInput,
  validateRoutine,
} from './routineDraft.ts'
import ToleranceField from './ToleranceField.tsx'
import TypePicker from './TypePicker.tsx'
import VitalsFields from './VitalsFields.tsx'

type RoutineFormProps = {
  routine?: Routine
  onSubmit: (input: RoutineInput, effective: EffectiveChoice) => Promise<void>
}

const TIMINGS = [
  { value: 'fixed', label: 'Horário fixo' },
  { value: 'window', label: 'Numa janela' },
] as const

export default function RoutineForm({ routine, onSubmit }: RoutineFormProps) {
  const [draft, setDraft] = useState(() => toDraft(routine))
  const [effective, setEffective] = useState<EffectiveChoice>('now')
  const input = toInput(draft, routine?.id)
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const problem = validateRoutine(draft)
    if (problem) throw new Error(problem)
    await onSubmit(input, effective)
  })

  const change = (patch: Partial<RoutineDraft>) =>
    setDraft((current) => ({ ...current, ...patch }))

  // O nome acompanha o tipo enquanto a pessoa não o tiver escrito.
  function changeType(type: RoutineType) {
    const untouched =
      draft.name === '' || draft.name === ROUTINE_TYPE_LABELS[draft.type]
    change({ type, ...(untouched && { name: ROUTINE_TYPE_LABELS[type] }) })
  }

  return (
    <form className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        <FormSection title="Que tipo de cuidado?">
          <TypePicker value={draft.type} onChange={changeType} />
          <Field label="Nome">
            <input
              required
              value={draft.name}
              onChange={(event) => change({ name: event.target.value })}
            />
          </Field>
        </FormSection>
        {draft.type === 'vitals' && (
          <FormSection title="Quando avisar a família">
            <VitalsFields draft={draft} onChange={change} />
          </FormSection>
        )}
        <FormSection title="Quando">
          <Segmented
            label="Quando"
            options={[...TIMINGS]}
            value={draft.timingKind}
            onChange={(timingKind) => change({ timingKind })}
          />
          {draft.timingKind === 'fixed' ? (
            <Field label="Às">
              <input
                type="time"
                required
                value={draft.time}
                onChange={(event) => change({ time: event.target.value })}
              />
            </Field>
          ) : (
            <div className={styles.pair}>
              <Field label="Das">
                <input
                  type="time"
                  required
                  value={draft.from}
                  onChange={(event) => change({ from: event.target.value })}
                />
              </Field>
              <Field label="Até">
                <input
                  type="time"
                  required
                  value={draft.to}
                  onChange={(event) => change({ to: event.target.value })}
                />
              </Field>
            </div>
          )}
          <DaysFields
            label="Repete"
            days={draft.recurrence}
            onChange={(recurrence) => change({ recurrence })}
          />
          <ToleranceField
            value={draft.lateToleranceMinutes}
            onChange={(lateToleranceMinutes) =>
              change({ lateToleranceMinutes })
            }
          />
        </FormSection>
        <FormSection title="Outros">
          <Field label="Instruções">
            <input
              placeholder="Ex.: com apoio do andador"
              value={draft.instructions}
              onChange={(event) => change({ instructions: event.target.value })}
            />
          </Field>
          <EffectiveFrom value={effective} onChange={setEffective} />
        </FormSection>
      </div>
      <FormFooter
        error={error}
        preview={describeRoutine(input)}
        submitLabel="Salvar"
        pending={pending}
      />
    </form>
  )
}
