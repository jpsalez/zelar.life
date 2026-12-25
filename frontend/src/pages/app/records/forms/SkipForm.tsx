import { useEffect, useRef, useState } from 'react'
import type { CareRecord, RecordDraft, Task } from '../../../../api/records.ts'
import { hasCode } from '../../../../api/http.ts'
import InlineNotice from '../../../../components/InlineNotice.tsx'
import TextField from '../../../../components/TextField.tsx'
import { useFormSubmit } from '../../../../hooks/useFormSubmit.ts'
import { atClock, formatClock, toISODate } from '../../../../utils/date.ts'
import { newId } from '../../../../utils/id.ts'
import { clockProblem, defaultData } from '../recordData.ts'
import { type FormType, skipReasons } from '../recordLabels.ts'
import ReasonField from './ReasonField.tsx'
import styles from './SkipForm.module.css'

type SkipFormProps = {
  type: FormType
  title: string
  task?: Task
  record?: CareRecord // o que se corrige
  onSubmit: (draft: RecordDraft, existing?: CareRecord) => Promise<void>
  onDone: () => void
}

// "Não fiz": o porquê (frases prontas e texto livre) e a hora do registro.
export default function SkipForm({
  type,
  title,
  task,
  record: existing,
  onSubmit,
  onDone,
}: SkipFormProps) {
  const form = useRef<HTMLFormElement>(null)
  const [id] = useState(newId)
  // O servidor avisou que a dose já foi registrada: salvar de novo confirma.
  const [duplicate, setDuplicate] = useState(false)
  const [reason, setReason] = useState(existing?.reason ?? '')
  const [correction, setCorrection] = useState('')
  // O que ainda não saiu do aparelho muda sem deixar histórico.
  const correcting = existing !== undefined && !existing.unsent
  const [initialTime] = useState(() =>
    formatClock(existing ? new Date(existing.at) : new Date()),
  )
  const [time, setTime] = useState(initialTime)
  // dia do registro original (na edição só a hora muda)
  const [day] = useState(() =>
    toISODate(existing ? new Date(existing.at) : new Date()),
  )

  useEffect(() => {
    form.current?.querySelector('button')?.focus()
  }, [])

  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const problem = clockProblem(time, existing !== undefined)
    if (problem) throw new Error(problem)
    if (correcting && !correction.trim()) {
      throw new Error('Escreva o motivo da correção.')
    }
    try {
      await onSubmit(
        {
          id,
          taskId: task?.id ?? existing?.taskId,
          planVersion: task?.planVersion,
          status:
            existing?.status === 'notObserved' ? 'notObserved' : 'notDone',
          at: atClock(time, day).toISOString(),
          data: existing?.data ?? defaultData(type, task),
          reason: reason.trim(),
          note: existing?.note,
          correctionReason: correcting ? correction.trim() : undefined,
          confirmDuplicate: duplicate,
        },
        existing,
      )
    } catch (caught) {
      if (hasCode(caught, 'dose_already_recorded')) setDuplicate(true)
      throw caught
    }
    onDone()
  })

  const edited = time !== initialTime && !clockProblem(time, true)

  return (
    <form ref={form} className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        <p className={styles.task}>
          {title}
          {task?.time && ` · previsto ${task.time}`}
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
          {edited && task?.time && time !== task.time && (
            <p role="status" className={styles.hint}>
              Vai ficar registrado às {time} (previsto {task.time})
            </p>
          )}
        </div>
        {correcting && (
          <TextField
            required
            label="Motivo da correção"
            maxLength={500}
            value={correction}
            onChange={(event) => setCorrection(event.target.value)}
          />
        )}
      </div>
      <div className={styles.footer}>
        <InlineNotice message={error} />
        <button
          type="submit"
          className="button"
          disabled={pending || !reason.trim()}
        >
          {duplicate ? 'Registrar mesmo assim' : 'Salvar'}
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
