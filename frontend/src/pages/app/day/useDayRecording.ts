import { useState } from 'react'
import {
  type CareRecord,
  type ExtraRecord,
  getVitalsRanges,
  type RecordDraft,
  isSkipped,
  saveRecord,
  type Task,
  undoRecord,
  updateRecord,
} from '../../../api/records.ts'
import {
  CHANGED_MEANWHILE,
  conflictOf,
  errorMessage,
  hasCode,
} from '../../../api/http.ts'
import { withIntent } from '../../../api/intent.ts'
import { todayISO } from '../../../utils/date.ts'
import { canQuickRecord, defaultData } from '../records/recordData.ts'
import {
  type FormType,
  recordTitle,
  toFormType,
} from '../records/recordLabels.ts'
import type { Selection, Step } from '../records/RecordSheet.tsx'
import { criticalText } from '../records/vitals.ts'
import type { AppContext } from '../useAppContext.ts'

// Depois de gravar, a próxima tarefa sobe para o lugar da anterior: um segundo
// toque só vale depois que dá para ler o que mudou.
const LOCK_MS = 1500
// O formulário aberto repete o id: outro lançamento pede outro formulário.
const UNDONE =
  'Este registro foi desfeito. Feche e abra de novo para lançar outro.'

// Tudo o que as telas do dia fazem para registrar: o toque que grava com os
// valores padrão, o detalhe, o formulário, o "Não fiz", a escolha do tipo e o
// "Desfazer". `onChange`
// avisa as telas de que algo mudou, para buscarem de novo.
export function useDayRecording(
  patientId: string,
  onChange: () => void,
  raiseEmergency: AppContext['raiseEmergency'],
) {
  const [selection, setSelection] = useState<Selection | null>(null)
  const [choosingType, setChoosingType] = useState(false)
  const [error, setError] = useState('')
  const [last, setLast] = useState<{ id: string; message: string } | null>(null)
  const [locked, setLocked] = useState(false)

  function close() {
    setSelection(null)
    setChoosingType(false)
  }

  function open(task: Task) {
    const type = toFormType(task.recordType)
    if (!type) return
    const { record } = task
    const step = record ? (isSkipped(record) ? 'skip' : 'form') : 'detail'
    setSelection({ type, task, record, step })
  }

  // Um registro avulso, fora da régua.
  function openRecord({ record, taskTitle }: ExtraRecord) {
    const type = toFormType(record.data.type)
    if (!type) return
    const step = isSkipped(record) ? 'skip' : 'form'
    const title = taskTitle ?? recordTitle(record.data)
    setSelection({ type, record, title, step })
  }

  function skip(task: Task) {
    const type = toFormType(task.recordType)
    if (type) setSelection({ type, task, record: task.record, step: 'skip' })
  }

  // O servidor tem algo que a tela ainda não mostra: busca de novo e abre o
  // registro como está gravado, para corrigir. `resent`: era um lançamento, e
  // o id dele já tinha sido gravado com outro conteúdo.
  function catchUp(error: unknown, resent: boolean) {
    const current = conflictOf<CareRecord>(error)?.current
    if (current?.deletedAt) {
      setSelection((open) => open && { ...open, notice: UNDONE })
    } else if (current) {
      setSelection(
        (open) =>
          open && {
            ...open,
            record: current,
            step: isSkipped(current) ? 'skip' : 'form',
            notice: resent ? errorMessage(error) : CHANGED_MEANWHILE,
          },
      )
    }
    if (hasCode(error, 'conflict', 'dose_already_recorded')) onChange()
  }

  // Sem internet o servidor não vê o sinal crítico: a emergência dispara no
  // aparelho (contrato 10).
  async function raiseIfCritical({ data }: CareRecord) {
    if (data.type !== 'vitals') return
    const ranges = await getVitalsRanges(patientId).catch(() => ({}))
    const reason = criticalText(data, ranges)
    if (reason) raiseEmergency({ reason, source: 'vitals' })
  }

  async function save(
    draft: RecordDraft,
    existing?: CareRecord,
    title = selection?.task?.title ?? recordTitle(draft.data),
  ) {
    setLocked(!existing)
    try {
      if (existing) await updateRecord(existing, draft)
      else {
        const saved = await saveRecord(patientId, draft, title)
        const verb = draft.status === 'notDone' ? 'Não feito' : 'Registrado'
        setLast({ id: saved.id, message: `${verb}: ${title}` })
        if (saved.unsent) void raiseIfCritical(saved)
      }
    } catch (error) {
      setLocked(false)
      catchUp(error, !existing)
      throw error
    }
    if (!existing) setTimeout(() => setLocked(false), LOCK_MS)
    onChange()
  }

  async function undo() {
    if (!last) return
    setLast(null)
    setError('')
    try {
      await undoRecord(patientId, last.id)
    } catch (caught) {
      setError(errorMessage(caught))
    }
    onChange()
  }

  // Um toque registra com os valores padrão; o que exige valores abre o formulário.
  async function check(task: Task) {
    const type = toFormType(task.recordType)
    if (!type || locked) return
    if (!canQuickRecord(task)) {
      setSelection({ type, task, step: 'form' })
      return
    }
    setError('')
    try {
      await withIntent(
        `check:${patientId}:${todayISO()}:${task.id}`,
        (id, at) =>
          save(
            {
              id,
              taskId: task.id,
              planVersion: task.planVersion,
              status: 'done',
              at,
              data: defaultData(type, task),
            },
            undefined,
            task.title,
          ),
      )
    } catch (caught) {
      setError(errorMessage(caught))
    }
  }

  return {
    selection,
    choosingType,
    error,
    last,
    locked,
    save,
    undo,
    forgetLast: () => setLast(null),
    open,
    openRecord,
    skip,
    check,
    close,
    chooseType: () => setChoosingType(true),
    selectType: (type: FormType) => setSelection({ type, step: 'form' }),
    changeStep: (step: Step) =>
      setSelection((current) => current && { ...current, step }),
  }
}
