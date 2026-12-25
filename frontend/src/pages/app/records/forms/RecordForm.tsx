import { useEffect, useRef, useState } from 'react'
import type {
  Task,
  CareRecord,
  RecordData,
  RecordDraft,
} from '../../../../api/records.ts'
import { hasCode } from '../../../../api/http.ts'
import FormError from '../../../../components/FormError.tsx'
import TextField from '../../../../components/TextField.tsx'
import { useFormSubmit } from '../../../../hooks/useFormSubmit.ts'
import { atClock, formatClock, toISODate } from '../../../../utils/date.ts'
import { newId } from '../../../../utils/id.ts'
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
  record?: CareRecord // o que se corrige; sem ele, é um registro novo
  onSubmit: (draft: RecordDraft, existing?: CareRecord) => Promise<void>
  onDone: () => void
}

// Junta os campos do tipo, a hora e grava. Com um registro, abre em edição.
export default function RecordForm({
  type,
  task,
  record: existing,
  onSubmit,
  onDone,
}: RecordFormProps) {
  const { patient } = useAppContext()
  // Um id por formulário aberto: salvar de novo depois de uma queda não duplica.
  const [id] = useState(newId)
  const form = useRef<HTMLFormElement>(null)
  const [data, setData] = useState<RecordData>(
    () => existing?.data ?? defaultData(type, task),
  )
  const [time, setTime] = useState(() =>
    formatClock(existing ? new Date(existing.at) : new Date()),
  )
  const [confirming, setConfirming] = useState(false)
  const [justification, setJustification] = useState('')
  const [correction, setCorrection] = useState('')
  // O que ainda não saiu do aparelho muda sem deixar histórico.
  const correcting = existing !== undefined && !existing.unsent
  // O servidor avisou que a dose já foi registrada: salvar de novo confirma.
  const [duplicate, setDuplicate] = useState(false)
  // dia do registro original (na edição só a hora muda)
  const [openedAt] = useState(() =>
    existing ? new Date(existing.at) : new Date(),
  )
  const day = toISODate(openedAt)
  const ranges = useVitalsRanges(patient.id, type === 'vitals')

  useEffect(() => {
    form.current
      ?.querySelector<HTMLElement>('input, [role="radio"][tabindex="0"]')
      ?.focus()
  }, [])

  // O intervalo do "se necessário" vale para a hora digitada.
  const typed = clockProblem(time, true) ? openedAt : atClock(time, day)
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
    if (correcting && !correction.trim()) {
      throw new Error('Escreva o motivo da correção.')
    }
    if (critical && !confirming) {
      setConfirming(true)
      return
    }
    const draft: RecordDraft = {
      id,
      taskId: task?.id ?? existing?.taskId,
      planVersion: task?.planVersion,
      status: existing?.status === 'partial' ? 'partial' : 'done',
      reason: existing?.status === 'partial' ? existing.reason : undefined,
      at: atClock(time, day).toISOString(),
      data,
      note: existing?.note,
      overLimitReason: warning
        ? justification.trim()
        : existing?.overLimitReason,
      correctionReason: correcting ? correction.trim() : undefined,
      confirmDuplicate: duplicate,
    }
    try {
      await onSubmit(draft, existing)
    } catch (caught) {
      setConfirming(false)
      if (hasCode(caught, 'dose_already_recorded')) setDuplicate(true)
      throw caught
    }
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
        {existing?.overLimitReason && (
          <Notice tone="warning" title="Fora do limite">
            {existing.overLimitReason}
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
        {correcting && (
          <TextField
            required
            label="Motivo da correção"
            maxLength={500}
            value={correction}
            onChange={(event) => setCorrection(event.target.value)}
          />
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
            {duplicate ? 'Registrar mesmo assim' : 'Salvar'}
          </button>
        )}
      </div>
    </form>
  )
}
