import { useEffect, useRef, useState } from 'react'
import type {
  Task,
  CareRecord,
  RecordData,
  RecordDraft,
} from '../../../../api/records.ts'
import FormError from '../../../../components/FormError.tsx'
import TextField from '../../../../components/TextField.tsx'
import { useFormSubmit } from '../../../../hooks/useFormSubmit.ts'
import { atClock, formatClock } from '../../../../utils/date.ts'
import { useAppContext } from '../../useAppContext.ts'
import { defaultData, validate } from '../recordData.ts'
import type { FormType } from '../recordLabels.ts'
import { criticalText } from '../vitals.ts'
import { useVitalsRanges } from '../useVitalsRanges.ts'
import CriticalConfirm from './CriticalConfirm.tsx'
import RecordFields from './RecordFields.tsx'
import styles from './RecordForm.module.css'

const CLOCK_FORMAT = /^([01]\d|2[0-3]):[0-5]\d$/

type RecordFormProps = {
  type: FormType
  task?: Task
  onSubmit: (draft: RecordDraft, existing?: CareRecord) => Promise<void>
  onDone: () => void
}

// Junta os campos do tipo, a hora e grava. Com um registro do task, abre em
// edição.
export default function RecordForm({
  type,
  task,
  onSubmit,
  onDone,
}: RecordFormProps) {
  const { patient, shift } = useAppContext()
  const existing = task?.record
  const form = useRef<HTMLFormElement>(null)
  const [data, setData] = useState<RecordData>(
    () => existing?.data ?? defaultData(type, task),
  )
  const [time, setTime] = useState(() =>
    formatClock(existing ? new Date(existing.at) : new Date()),
  )
  const [confirming, setConfirming] = useState(false)
  // dia do registro original (na edição só a hora muda)
  const [day] = useState(() => (existing ? new Date(existing.at) : new Date()))
  const ranges = useVitalsRanges(patient.id, type === 'vitals')

  useEffect(() => {
    form.current
      ?.querySelector<HTMLElement>('input, [role="radio"][tabindex="0"]')
      ?.focus()
  }, [])

  const critical = data.type === 'vitals' ? criticalText(data, ranges) : ''

  function change(next: RecordData) {
    setData(next)
    setConfirming(false)
  }

  function checkTime() {
    if (!CLOCK_FORMAT.test(time)) {
      return 'Digite a hora assim: 20:45.'
    }
    if (existing) return null
    if (atClock(time) > new Date()) {
      return 'A hora não pode ser depois de agora.'
    }
    if (shift && time < shift.startedAt) {
      return `Use um horário do turno, a partir de ${shift.startedAt}.`
    }
    return null
  }

  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const problem = validate(data) ?? checkTime()
    if (problem) throw new Error(problem)
    if (critical && !confirming) {
      setConfirming(true)
      return
    }
    await onSubmit(
      { taskId: task?.id, at: atClock(time, day).toISOString(), data },
      existing,
    )
    onDone()
  })

  return (
    <form ref={form} className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        <RecordFields data={data} ranges={ranges} onChange={change} />
        <TextField
          required
          label="Hora"
          inputMode="numeric"
          placeholder="HH:MM"
          maxLength={5}
          value={time}
          onChange={(event) => setTime(event.target.value)}
        />
        <FormError message={error} />
      </div>
      <div className={styles.footer}>
        {confirming ? (
          <CriticalConfirm
            message={critical}
            pending={pending}
            onFix={() => setConfirming(false)}
          />
        ) : (
          <button type="submit" className="button" disabled={pending}>
            Salvar
          </button>
        )}
      </div>
    </form>
  )
}
