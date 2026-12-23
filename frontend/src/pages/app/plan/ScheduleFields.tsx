import type { Schedule } from '../../../api/plan.ts'
import Segmented from '../../../components/Segmented.tsx'
import { hoursText, joinList } from '../../../utils/planText.ts'
import Field from './Field.tsx'
import Notice from './Notice.tsx'
import { closestDoses, type MedicationDraft } from './medicationDraft.ts'
import styles from './PlanForm.module.css'
import TimesField from './TimesField.tsx'

type ScheduleFieldsProps = {
  draft: MedicationDraft
  onChange: (patch: Partial<MedicationDraft>) => void
}

const KINDS: { value: Schedule['kind']; label: string }[] = [
  { value: 'fixed', label: 'Horários fixos' },
  { value: 'interval', label: 'A cada X horas' },
  { value: 'as_needed', label: 'Se necessário' },
]
const INTERVALS = [1, 2, 3, 4, 6, 8, 12, 24]

// "Quando": o seletor de modo e os horários do modo escolhido. Os ajustes
// ficam em ScheduleOptions.
export default function ScheduleFields({
  draft,
  onChange,
}: ScheduleFieldsProps) {
  const close = draft.kind === 'fixed' ? closestDoses(draft.times) : null
  const hours = (name: 'everyHours' | 'minIntervalHours', label: string) => (
    <Field label={label} select>
      <select
        value={draft[name]}
        onChange={(event) => onChange({ [name]: Number(event.target.value) })}
      >
        {INTERVALS.map((value) => (
          <option key={value} value={value}>
            {hoursText(value)}
          </option>
        ))}
      </select>
    </Field>
  )

  return (
    <>
      <Segmented
        label="Quando"
        options={KINDS}
        value={draft.kind}
        onChange={(kind) => onChange({ kind })}
      />
      {draft.kind === 'fixed' && (
        <>
          <TimesField
            times={draft.times}
            onChange={(times) => onChange({ times })}
          />
          {close && (
            <Notice
              tone="warning"
              title={`Duas doses muito próximas: ${joinList(close)}`}
            >
              Confira com o médico. Você ainda pode salvar.
            </Notice>
          )}
        </>
      )}
      {draft.kind === 'interval' && (
        <div className={styles.pair}>
          {hours('everyHours', 'De quanto em quanto tempo')}
          <Field label="Começando às">
            <input
              type="time"
              required
              value={draft.startsAt}
              onChange={(event) => onChange({ startsAt: event.target.value })}
            />
          </Field>
        </div>
      )}
      {draft.kind === 'as_needed' && (
        <>
          <Field label="Para quê">
            <input
              required
              placeholder="Ex.: dor ou febre"
              value={draft.reason}
              onChange={(event) => onChange({ reason: event.target.value })}
            />
          </Field>
          <div className={styles.pair}>
            {hours('minIntervalHours', 'Mínimo entre doses')}
            <Field label="Máximo por dia">
              <input
                type="number"
                inputMode="numeric"
                min={1}
                required
                value={draft.maxPerDay}
                onChange={(event) =>
                  onChange({ maxPerDay: event.target.value })
                }
              />
            </Field>
          </div>
        </>
      )}
    </>
  )
}
