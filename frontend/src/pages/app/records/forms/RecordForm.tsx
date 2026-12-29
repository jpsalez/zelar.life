import { useEffect, useRef, useState } from 'react'
import {
  type CareRecord,
  isBeyondTolerance,
  isSkipped,
  type RecordData,
  type RecordDraft,
  type Task,
} from '../../../../api/records.ts'
import { hasCode } from '../../../../api/http.ts'
import FormError from '../../../../components/FormError.tsx'
import TextField from '../../../../components/TextField.tsx'
import { useFormSubmit } from '../../../../hooks/useFormSubmit.ts'
import { atClock, dayName } from '../../../../utils/date.ts'
import { newId } from '../../../../utils/id.ts'
import Notice from '../../plan/Notice.tsx'
import { useAppContext } from '../../useAppContext.ts'
import {
  asNeededWarning,
  clockProblem,
  defaultData,
  recordDay,
  startMoment,
  validate,
} from '../recordData.ts'
import type { FormType } from '../recordLabels.ts'
import { alarmText, criticalText } from '../vitals.ts'
import { useVitalsRanges } from '../useVitalsRanges.ts'
import CriticalConfirm from './CriticalConfirm.tsx'
import QuickReasons from './QuickReasons.tsx'
import ReasonField from './ReasonField.tsx'
import RecordFields from './RecordFields.tsx'
import styles from './RecordForm.module.css'

const DELAY_REASONS = ['Estava dormindo', 'Não quis na hora', 'Esqueci']

type RecordFormProps = {
  type: FormType
  task?: Task
  record?: CareRecord // o que se corrige; sem ele, é um registro novo
  warned?: boolean // o aviso do remédio parecido já está à vista
  onSubmit: (
    draft: RecordDraft,
    existing?: CareRecord,
    alarm?: string, // o motivo da emergência que gravar isto dispara
  ) => Promise<void>
  onDone: () => void
}

// Junta os campos do tipo, a hora e grava. Com um registro, abre em edição.
export default function RecordForm({
  type,
  task,
  record: existing,
  warned = false,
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
  const [start] = useState(() => startMoment(task, existing))
  const [time, setTime] = useState(start.time)
  const day = recordDay(time, start, task, existing)
  const [delayReason, setDelayReason] = useState(
    existing?.status === 'done' ? (existing.reason ?? '') : '',
  )
  const [confirming, setConfirming] = useState(false)
  const [justification, setJustification] = useState('')
  const [correction, setCorrection] = useState('')
  // O que ainda não saiu do aparelho muda sem deixar histórico.
  // De "não feito" para "feito": o motivo da correção é a própria troca.
  const switching = existing !== undefined && isSkipped(existing)
  const correcting = existing !== undefined && !existing.unsent && !switching
  // O servidor pediu para conferir (dose já registrada; remédio do plano, das
  // alergias ou parecido com um já dado): salvar de novo confirma cada um.
  const [duplicate, setDuplicate] = useState(false)
  const [medicationSeen, setMedicationSeen] = useState(warned)
  const ranges = useVitalsRanges(patient.id, type === 'vitals')

  useEffect(() => {
    form.current
      ?.querySelector<HTMLElement>('input, [role="radio"][tabindex="0"]')
      ?.focus()
  }, [])

  // O intervalo do "se necessário" vale para a hora digitada.
  const typed = atClock(clockProblem(time, true) ? start.time : time, day)
  const warning = task && !existing ? asNeededWarning(task, typed) : null
  const partial = existing?.status === 'partial'
  const delayed =
    !partial &&
    task !== undefined &&
    isBeyondTolerance(task, typed.toISOString())
  // Só a tarefa sabe se atrasou; o avulso mantém o que já tinha.
  const doneReason = task
    ? (delayed && delayReason.trim()) || undefined
    : switching
      ? undefined
      : existing?.reason

  const critical = data.type === 'vitals' ? criticalText(data, ranges) : ''

  const alarms = alarmText(
    { data, at: typed.toISOString() },
    ranges,
    existing?.data,
  )

  function change(next: RecordData) {
    setData(next)
    setConfirming(false)
    // Confirmado para um remédio, não vale para outro nome.
    if (!task) setMedicationSeen(false)
  }

  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const problem =
      validate(data) ?? clockProblem(time, existing !== undefined, day)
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
      status: partial ? 'partial' : 'done',
      reason: partial ? existing.reason : doneReason,
      at: atClock(time, day).toISOString(),
      data,
      note: existing?.note,
      overLimitReason: warning
        ? justification.trim()
        : existing?.overLimitReason,
      correctionReason: switching
        ? 'Marcado como feito'
        : correcting
          ? correction.trim()
          : undefined,
      confirmDuplicate: duplicate,
      confirmMedication: medicationSeen,
    }
    try {
      await onSubmit(draft, existing, alarms)
    } catch (caught) {
      setConfirming(false)
      if (hasCode(caught, 'dose_already_recorded')) setDuplicate(true)
      if (hasCode(caught, 'medication_to_confirm')) setMedicationSeen(true)
      throw caught
    }
    onDone()
  })

  return (
    <form ref={form} className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        {warning && (
          <Notice tone="warning" title={warning}>
            Registre só se a dose já foi dada. Quem organiza o cuidado vai ser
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
        {delayed && (
          <>
            <QuickReasons
              label="Por que atrasou? (opcional)"
              options={DELAY_REASONS}
              value={delayReason}
              onChange={setDelayReason}
            />
            <ReasonField
              value={delayReason}
              onChange={setDelayReason}
              label="Motivo do atraso"
              placeholder="Ou escreva o motivo"
            />
          </>
        )}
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
      </div>
      <div className={styles.footer}>
        {task && day !== task.date && !clockProblem(time, true) && (
          <p role="status" className={styles.day}>
            {dayName(day)}, {time}
          </p>
        )}
        <FormError message={error} />
        {confirming ? (
          <CriticalConfirm
            message={critical}
            alarms={alarms !== ''}
            pending={pending}
            onFix={() => setConfirming(false)}
          />
        ) : (
          <button type="submit" className="button" disabled={pending}>
            {duplicate || medicationSeen ? 'Registrar mesmo assim' : 'Salvar'}
          </button>
        )}
      </div>
    </form>
  )
}
