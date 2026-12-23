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
import Notice from '../../plan/Notice.tsx'
import { useAppContext } from '../../useAppContext.ts'
import {
  asNeededWarning,
  clockProblem,
  defaultData,
  validate,
} from '../recordData.ts'
import type { FormType } from '../recordLabels.ts'
import { criticalText } from '../vitals.ts'
import { useVitalsRanges } from '../useVitalsRanges.ts'
import CriticalConfirm from './CriticalConfirm.tsx'
import ReasonField from './ReasonField.tsx'
import RecordFields from './RecordFields.tsx'
import styles from './RecordForm.module.css'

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
  const { patient } = useAppContext()
  const existing = task?.record
  const form = useRef<HTMLFormElement>(null)
  const [data, setData] = useState<RecordData>(
    () => existing?.data ?? defaultData(type, task),
  )
  const [time, setTime] = useState(() =>
    formatClock(existing ? new Date(existing.at) : new Date()),
  )
  const [confirming, setConfirming] = useState(false)
  const [justification, setJustification] = useState('')
  // dia do registro original (na edição só a hora muda)
  const [day] = useState(() => (existing ? new Date(existing.at) : new Date()))
  const ranges = useVitalsRanges(patient.id, type === 'vitals')

  useEffect(() => {
    form.current
      ?.querySelector<HTMLElement>('input, [role="radio"][tabindex="0"]')
      ?.focus()
  }, [])

  // O intervalo do "se necessário" vale para a hora digitada.
  const typed = clockProblem(time, true) ? day : atClock(time, day)
  const warning = task && !existing ? asNeededWarning(task, typed) : null

  const critical = data.type === 'vitals' ? criticalText(data, ranges) : ''

  function change(next: RecordData) {
    setData(next)
    setConfirming(false)
  }

  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const problem = validate(data) ?? clockProblem(time, existing !== undefined)
    if (problem) throw new Error(problem)
    if (warning && !justification.trim()) {
      throw new Error('Explique por que a dose foi dada.')
    }
    if (critical && !confirming) {
      setConfirming(true)
      return
    }
    await onSubmit(
      {
        taskId: task?.id,
        at: atClock(time, day).toISOString(),
        data,
        overLimit: warning ? { reason: justification.trim() } : undefined,
      },
      existing,
    )
    onDone()
  })

  return (
    <form ref={form} className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        {warning && (
          <Notice tone="warning" title={warning}>
            Registre só se a dose já foi dada. O familiar responsável vai ser
            avisado.
          </Notice>
        )}
        {existing?.overLimit && (
          <Notice tone="warning" title="Fora do limite">
            {existing.overLimit.reason}
          </Notice>
        )}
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
        {warning && (
          <>
            <p className="label">Por que foi dada?</p>
            <ReasonField value={justification} onChange={setJustification} />
          </>
        )}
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
