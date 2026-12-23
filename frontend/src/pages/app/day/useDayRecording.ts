import { useState } from 'react'
import {
  type CareRecord,
  type RecordDraft,
  saveRecord,
  type Task,
  undoRecord,
  updateRecord,
} from '../../../api/records.ts'
import { canQuickRecord, defaultData } from '../records/recordData.ts'
import {
  type FormType,
  recordTitle,
  toFormType,
} from '../records/recordLabels.ts'
import type { Selection, Step } from '../records/RecordSheet.tsx'

const SAVE_ERROR = 'Não consegui salvar. Tente de novo.'
// Depois de gravar, a próxima tarefa sobe para o lugar da anterior: um segundo
// toque só vale depois que dá para ler o que mudou.
const LOCK_MS = 1500

// Tudo o que as telas do dia fazem para registrar: o toque que grava com os
// valores padrão, o detalhe, o formulário, o "Não fiz", a escolha do tipo e o
// "Desfazer". `onChange`
// avisa as telas de que algo mudou, para buscarem de novo.
export function useDayRecording(
  patientId: string,
  offShift: boolean,
  onChange: () => void,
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
    const step = record ? (record.skipped ? 'skip' : 'form') : 'detail'
    setSelection({ type, task, step })
  }

  function skip(task: Task) {
    const type = toFormType(task.recordType)
    if (type) setSelection({ type, task, step: 'skip' })
  }

  async function save(
    draft: RecordDraft,
    existing?: CareRecord,
    title = selection?.task?.title ?? recordTitle(draft.data),
  ) {
    try {
      if (existing) {
        await updateRecord(existing.id, draft.data, draft.at, draft.skipped)
      } else {
        setLocked(true)
        const { id } = await saveRecord(patientId, draft, offShift)
        const verb = draft.skipped ? 'Não feito' : 'Registrado'
        setLast({ id, message: `${verb}: ${title}` })
        setTimeout(() => setLocked(false), LOCK_MS)
      }
    } catch {
      setLocked(false)
      throw new Error(SAVE_ERROR)
    }
    onChange()
  }

  async function undo() {
    if (!last) return
    setLast(null)
    await undoRecord(last.id)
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
      await save(
        {
          taskId: task.id,
          at: new Date().toISOString(),
          data: defaultData(type, task),
        },
        undefined,
        task.title,
      )
    } catch {
      setError(SAVE_ERROR)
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
    skip,
    check,
    close,
    chooseType: () => setChoosingType(true),
    selectType: (type: FormType) => setSelection({ type, step: 'form' }),
    changeStep: (step: Step) =>
      setSelection((current) => current && { ...current, step }),
  }
}
