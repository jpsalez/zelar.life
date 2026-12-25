import { useState } from 'react'
import type {
  Medication,
  MedicationForm as FormKind,
  MedicationInput,
  MedicationRoute,
  PrescriptionItem,
} from '../../../api/plan.ts'
import { hasCode } from '../../../api/http.ts'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import type { EffectiveChoice } from '../../../utils/date.ts'
import {
  describeMedication,
  FORM_LABELS,
  ROUTE_LABELS,
} from '../../../utils/planText.ts'
import { type Option, toOptions } from '../../../utils/radio.ts'
import Chips from './Chips.tsx'
import EffectiveFrom from './EffectiveFrom.tsx'
import Field from './Field.tsx'
import FormFooter from './FormFooter.tsx'
import FormSection from './FormSection.tsx'
import Notice from './Notice.tsx'
import {
  isFilled,
  type MedicationDraft,
  toDraft,
  toInput,
  validateMedication,
} from './medicationDraft.ts'
import styles from './PlanForm.module.css'
import ScheduleFields from './ScheduleFields.tsx'
import ScheduleOptions from './ScheduleOptions.tsx'

type MedicationFormProps = {
  // Ao editar, a medicação; na foto da receita, os campos lidos.
  medication?: Medication
  prefill?: PrescriptionItem
  receipt?: { index: number; total: number }
  onSubmit: (
    input: MedicationInput,
    effective: EffectiveChoice,
    confirmAllergy: boolean,
  ) => Promise<void>
}

const DURATIONS = [
  { value: 'continuous', label: 'Contínuo' },
  { value: 'period', label: 'Até uma data' },
] as const

const FORMS = toOptions(FORM_LABELS)
const ROUTES = toOptions(ROUTE_LABELS)

const renderOptions = (options: Option<string>[]) =>
  options.map(({ value, label }) => (
    <option key={value} value={value}>
      {label}
    </option>
  ))

export default function MedicationForm({
  medication,
  prefill,
  receipt,
  onSubmit,
}: MedicationFormProps) {
  const [draft, setDraft] = useState(() => toDraft(medication ?? prefill))
  const [effective, setEffective] = useState<EffectiveChoice>('now')
  // O servidor avisou de alergia: salvar de novo confirma.
  const [confirmAllergy, setConfirmAllergy] = useState(false)
  const input = toInput(draft)
  const lastReceipt = !receipt || receipt.index === receipt.total - 1
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const problem = validateMedication(draft)
    if (problem) throw new Error(problem)
    try {
      await onSubmit(input, effective, confirmAllergy)
    } catch (caught) {
      if (hasCode(caught, 'allergy_match')) setConfirmAllergy(true)
      throw caught
    }
  })

  function change(patch: Partial<MedicationDraft>) {
    if (patch.name !== undefined) setConfirmAllergy(false)
    setDraft((current) => ({ ...current, ...patch }))
  }

  const submitLabel = confirmAllergy
    ? 'Salvar mesmo assim'
    : lastReceipt
      ? 'Salvar'
      : 'Salvar e ver a próxima'

  return (
    <form className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        {receipt && (
          <Notice
            title={`Receita ${receipt.index + 1} de ${receipt.total} · Confira antes de salvar`}
          >
            Preenchi pelo que li na foto. Corrija o que estiver errado.
          </Notice>
        )}
        <Field label="Nome do remédio">
          <input
            required
            value={draft.name}
            onChange={(event) => change({ name: event.target.value })}
          />
        </Field>
        <Field label="Dose">
          <input
            placeholder="Ex.: 50 mg"
            value={draft.strength}
            onChange={(event) => change({ strength: event.target.value })}
          />
        </Field>
        <ScheduleFields draft={draft} onChange={change} />
        {/* Campo inválido lá dentro abre o bloco, para o aviso aparecer. */}
        <details
          className={styles.more}
          open={receipt !== undefined || medication !== undefined}
          onInvalidCapture={(event) => {
            event.currentTarget.open = true
          }}
        >
          <summary>Mais opções</summary>
          <div className={styles.fields}>
            <div className={styles.pair}>
              <Field label="Forma" select>
                <select
                  required
                  value={draft.form}
                  onChange={(event) =>
                    change({ form: event.target.value as FormKind })
                  }
                >
                  {!draft.form && <option value="">Escolha</option>}
                  {renderOptions(FORMS)}
                </select>
              </Field>
              <Field label="Quantidade por dose">
                <input
                  inputMode="decimal"
                  required
                  value={draft.amount}
                  onChange={(event) => change({ amount: event.target.value })}
                />
              </Field>
              <Field label="Via" select>
                <select
                  required
                  value={draft.route}
                  onChange={(event) =>
                    change({ route: event.target.value as MedicationRoute })
                  }
                >
                  {!draft.route && <option value="">Escolha</option>}
                  {renderOptions(ROUTES)}
                </select>
              </Field>
            </div>
            {draft.kind !== 'as_needed' && (
              <ScheduleOptions draft={draft} onChange={change} />
            )}
            <FormSection title="Por quanto tempo">
              <Chips
                label="Por quanto tempo"
                showLabel={false}
                options={[...DURATIONS]}
                value={draft.durationKind}
                onChange={(durationKind) => change({ durationKind })}
              />
              {draft.durationKind === 'period' && (
                <Field label="Até">
                  <input
                    type="date"
                    required
                    value={draft.until}
                    onChange={(event) => change({ until: event.target.value })}
                  />
                </Field>
              )}
            </FormSection>
            <Field label="Receitado por">
              <input
                value={draft.prescribedBy}
                onChange={(event) =>
                  change({ prescribedBy: event.target.value })
                }
              />
            </Field>
            <Field label="Observações">
              <input
                placeholder="Ex.: tomar com água"
                value={draft.notes}
                onChange={(event) => change({ notes: event.target.value })}
              />
            </Field>
            <EffectiveFrom value={effective} onChange={setEffective} />
          </div>
        </details>
      </div>
      <FormFooter
        error={error}
        preview={
          isFilled(draft)
            ? describeMedication(input)
            : 'Preencha os campos em branco.'
        }
        submitLabel={submitLabel}
        pending={pending}
      />
    </form>
  )
}
