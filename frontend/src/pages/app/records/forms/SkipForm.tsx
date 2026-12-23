import { useEffect, useRef, useState } from 'react'
import type { CareRecord, RecordDraft, Task } from '../../../../api/records.ts'
import InlineNotice from '../../../../components/InlineNotice.tsx'
import TextField from '../../../../components/TextField.tsx'
import { useFormSubmit } from '../../../../hooks/useFormSubmit.ts'
import { atClock, formatClock } from '../../../../utils/date.ts'
import { clockProblem, defaultData } from '../recordData.ts'
import { type FormType, skipReasons } from '../recordLabels.ts'
import ReasonField from './ReasonField.tsx'
import styles from './SkipForm.module.css'

type SkipFormProps = {
  type: FormType
  task: Task
  onSubmit: (draft: RecordDraft, existing?: CareRecord) => Promise<void>
  onDone: () => void
}

// "Não fiz": o porquê (frases prontas e texto livre) e a hora do registro.
export default function SkipForm({
  type,
  task,
  onSubmit,
  onDone,
}: SkipFormProps) {
  const form = useRef<HTMLFormElement>(null)
  const existing = task.record
  const [reason, setReason] = useState(existing?.skipped?.reason ?? '')
  const [initialTime] = useState(() =>
    formatClock(existing ? new Date(existing.at) : new Date()),
  )
  const [time, setTime] = useState(initialTime)
  // dia do registro original (na edição só a hora muda)
  const [day] = useState(() => (existing ? new Date(existing.at) : new Date()))

  useEffect(() => {
    form.current?.querySelector('button')?.focus()
  }, [])

  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const problem = clockProblem(time, existing !== undefined)
    if (problem) throw new Error(problem)
    await onSubmit(
      {
        taskId: task.id,
        at: atClock(time, day).toISOString(),
        data: existing?.data ?? defaultData(type, task),
        skipped: { reason: reason.trim() },
      },
      existing,
    )
    onDone()
  })

  const edited = time !== initialTime && !clockProblem(time, true)

  return (
    <form ref={form} className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        <p className={styles.task}>
          {task.title} · previsto {task.time}
        </p>
        <div className={styles.field}>
          <p id="skip-reason" className={styles.label}>
            Por quê?
          </p>
          <div
            className={styles.chips}
            role="group"
            aria-labelledby="skip-reason"
          >
            {skipReasons(type).map((phrase) => (
              <button
                key={phrase}
                type="button"
                className={styles.chip}
                aria-pressed={reason === phrase}
                onClick={() => setReason(phrase)}
              >
                {phrase}
              </button>
            ))}
          </div>
        </div>
        <ReasonField value={reason} onChange={setReason} />
        <div className={styles.field}>
          <div className={styles.time}>
            <TextField
              required
              label="Hora do registro"
              inputMode="numeric"
              placeholder="HH:MM"
              maxLength={5}
              value={time}
              onChange={(event) => setTime(event.target.value)}
            />
          </div>
          {edited && time !== task.time && (
            <p role="status" className={styles.hint}>
              Vai ficar registrado às {time} (previsto {task.time})
            </p>
          )}
        </div>
      </div>
      <div className={styles.footer}>
        <InlineNotice message={error} />
        <button
          type="submit"
          className="button"
          disabled={pending || !reason.trim()}
        >
          Salvar
        </button>
        <button
          type="button"
          className="button button-secondary"
          onClick={onDone}
        >
          Cancelar
        </button>
      </div>
    </form>
  )
}
