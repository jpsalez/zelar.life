import { useEffect, useRef, useState } from 'react'
import {
  type CareRecord,
  isSkipped,
  type RecordDraft,
  type Task,
} from '../../../../api/records.ts'
import { hasCode } from '../../../../api/http.ts'
import InlineNotice from '../../../../components/InlineNotice.tsx'
import TextField from '../../../../components/TextField.tsx'
import { useFormSubmit } from '../../../../hooks/useFormSubmit.ts'
import { atClock, dayName } from '../../../../utils/date.ts'
import { newId } from '../../../../utils/id.ts'
import {
  clockProblem,
  defaultData,
  recordDay,
  startMoment,
} from '../recordData.ts'
import { type FormType, skipReasons } from '../recordLabels.ts'
import QuickReasons from './QuickReasons.tsx'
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
  // De "feito" para "não feito": o motivo da correção é a própria troca.
  const switching = existing !== undefined && !isSkipped(existing)
  // O motivo de um "feito" é o do atraso: não vale aqui.
  const [reason, setReason] = useState(
    switching ? '' : (existing?.reason ?? ''),
  )
  const [correction, setCorrection] = useState('')
  // O que ainda não saiu do aparelho muda sem deixar histórico.
  const correcting = existing !== undefined && !existing.unsent && !switching
  const [start] = useState(() => startMoment(task, existing))
  const [time, setTime] = useState(start.time)
  const day = recordDay(time, start, task, existing)

  useEffect(() => {
    form.current?.querySelector('button')?.focus()
  }, [])

  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const problem = clockProblem(time, existing !== undefined, day)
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
          correctionReason: switching
            ? 'Marcado como não feito'
            : correcting
              ? correction.trim()
              : undefined,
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

  const valid = !clockProblem(time, true)
  const edited = valid && time !== start.time

  return (
    <form ref={form} className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        <p className={styles.task}>
          {title}
          {task?.time && ` · previsto ${task.time}`}
        </p>
        <QuickReasons
          label="Por quê?"
          options={skipReasons(type)}
          value={reason}
          onChange={setReason}
        />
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
          {valid && task && day !== task.date ? (
            <p role="status" className={styles.hint}>
              {dayName(day)}, {time}
              {task.time && ` (previsto ${task.time})`}
            </p>
          ) : (
            edited &&
            task?.time &&
            time !== task.time && (
              <p role="status" className={styles.hint}>
                Vai ficar registrado às {time} (previsto {task.time})
              </p>
            )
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
