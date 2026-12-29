import { useState } from 'react'
import {
  deletePlanItem,
  type PlanItemRef,
  type RoutineInput,
  saveRoutine,
} from '../../../api/plan.ts'
import {
  type CareRecord,
  type ExtraRecord,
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
import { addDays, formatDayMonth, todayISO } from '../../../utils/date.ts'
import { canQuickRecord, defaultData } from '../records/recordData.ts'
import {
  type FormType,
  recordTitle,
  toFormType,
} from '../records/recordLabels.ts'
import type { Selection, Step } from '../records/useRecordContent.tsx'
import type { AppContext } from '../useAppContext.ts'

// Depois de gravar, a próxima tarefa sobe para o lugar da anterior: um segundo
// toque só vale depois que dá para ler o que mudou.
const LOCK_MS = 1500
// O formulário aberto repete o id: outro lançamento pede outro formulário.
const UNDONE =
  'Este registro foi desfeito. Feche e abra de novo para lançar outro.'

type LastSaved = {
  ids: string[] // registros
  added?: PlanItemRef // ou a tarefa criada
  message: string
  slot?: string // o horário do cartão "Agora" que ficou todo feito
}

const stepOf = (record: CareRecord) => (isSkipped(record) ? 'skip' : 'form')

// ", amanhã" ou ", 3 de janeiro": o que não é de hoje não aparece na lista aberta.
function dayOf({ recurrence }: RoutineInput) {
  if (recurrence.kind !== 'once' || recurrence.date === todayISO()) return ''
  const tomorrow = recurrence.date === addDays(todayISO(), 1)
  return `, ${tomorrow ? 'amanhã' : formatDayMonth(recurrence.date)}`
}

// O que se vê ao abrir a tarefa: o detalhe ou, se já foi respondida, o registro.
export function selectionOf(task: Task): Selection | null {
  const type = toFormType(task.recordType)
  if (!type) return null
  const { record } = task
  const step = task.otherRecords?.length
    ? 'records'
    : record
      ? stepOf(record)
      : 'detail'
  return { type, task, record, step }
}

function upToDate(selection: Selection | null, tasks: Task[] | null) {
  if (selection?.step !== 'detail' && selection?.step !== 'records') {
    return selection
  }
  const task = tasks?.find(({ id }) => id === selection.task?.id)
  return task ? selectionOf(task) : selection
}

// Tudo o que as telas do dia fazem para registrar: o toque que grava com os
// valores padrão, o detalhe, o formulário, o "Não fiz", a escolha do tipo e o
// "Desfazer". `onChange` avisa que algo mudou, para buscar de novo.
export function useDayRecording(
  patientId: string,
  onChange: () => void,
  raiseEmergency: AppContext['raiseEmergency'],
) {
  const [selection, setSelection] = useState<Selection | null>(null)
  const [choosingType, setChoosingType] = useState(false)
  const [error, setError] = useState('')
  const [last, setLast] = useState<LastSaved | null>(null)
  const [locked, setLocked] = useState(false)

  // O detalhe aberto acompanha a lista (outra pessoa, ou o "Falar", pode ter
  // registrado), e as ações partem do que está à vista.
  const [seen, setSeen] = useState<Task[] | null>(null)
  function follow(tasks: Task[] | null) {
    if (tasks === seen) return
    setSeen(tasks)
    setSelection((current) => upToDate(current, tasks))
  }

  function close() {
    setSelection(null)
    setChoosingType(false)
  }

  const open = (task: Task) => setSelection(selectionOf(task))

  // Direto no formulário, que pergunta a que horas foi.
  function fill(task: Task, notice?: string) {
    const type = toFormType(task.recordType)
    if (type)
      setSelection({
        type,
        task,
        step: 'form',
        notice,
        warned: Boolean(notice),
      })
  }

  // Um registro avulso, fora do horário.
  function openRecord({ record, taskTitle }: ExtraRecord) {
    const type = toFormType(record.data.type)
    if (!type) return
    const step = stepOf(record)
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
            step: stepOf(current),
            notice: resent ? errorMessage(error) : CHANGED_MEANWHILE,
          },
      )
    }
    if (hasCode(error, 'conflict', 'dose_already_recorded')) onChange()
  }

  // `alarm`: o servidor não dispara sozinho por um sinal crítico; quem dispara é
  // o app, depois de a pessoa confirmar o valor (docs/backend/07, regra 10).
  async function save(
    draft: RecordDraft,
    existing?: CareRecord,
    alarm?: string,
  ) {
    const title = selection?.task?.title ?? recordTitle(draft.data)
    setLocked(!existing)
    try {
      if (existing) await updateRecord(existing, draft)
      else {
        const saved = await saveRecord(patientId, draft, title)
        const verb = draft.status === 'notDone' ? 'Não feito' : 'Registrado'
        setLast({ ids: [saved.id], message: `${verb}: ${title}` })
      }
      if (alarm) raiseEmergency({ reason: alarm, source: 'vitals' })
    } catch (error) {
      setLocked(false)
      catchUp(error, !existing)
      throw error
    }
    if (!existing) setTimeout(() => setLocked(false), LOCK_MS)
    onChange()
  }

  // Apagado o registro, a tarefa volta a pedir resposta (ou fica com o outro).
  async function remove({ id }: CareRecord) {
    await undoRecord(patientId, id)
    setLast(null)
    close()
    onChange()
  }

  async function addTask(input: RoutineInput) {
    const { id, version } = await saveRoutine(patientId, input, {
      effectiveFrom: new Date().toISOString(),
    })
    setLast({
      ids: [],
      added: { kind: 'routine', id, version },
      message: `Tarefa adicionada: ${input.name}${dayOf(input)}`,
    })
    onChange()
  }

  async function undo() {
    if (!last) return
    setLast(null)
    // Ao lado da lista, o registro desfeito pode estar aberto.
    if (selection?.record && last.ids.includes(selection.record.id)) close()
    setError('')
    const remaining = [...last.ids]
    try {
      if (last.added) await deletePlanItem(patientId, last.added)
      while (remaining.length) {
        await undoRecord(patientId, remaining[0])
        remaining.shift()
      }
    } catch (caught) {
      setError(errorMessage(caught))
      // O que falta desfazer continua à mão.
      setLast({ ...last, ids: remaining, slot: undefined })
    }
    onChange()
  }

  const quickSave = (task: Task, type: FormType) =>
    withIntent(`check:${patientId}:${task.date}:${task.id}`, (id, at) =>
      saveRecord(
        patientId,
        {
          id,
          taskId: task.id,
          planVersion: task.planVersion,
          status: 'done',
          at,
          data: defaultData(type, task),
        },
        task.title,
      ),
    )

  // Um toque registra com os valores padrão; o que exige valores, ou é de um dia
  // que já passou, abre o formulário depois dos outros. `slot`: veio do cartão
  // "Agora".
  async function check(tasks: Task[], slot?: string) {
    if (locked) return
    setLocked(true)
    setError('')
    const quick = tasks.filter(
      (task) => canQuickRecord(task) && task.date >= todayISO(),
    )
    const needsForm = tasks.find((task) => !quick.includes(task))
    const ids: string[] = []
    let complete = !needsForm
    let unsaved = needsForm
    let notice: string | undefined
    try {
      for (const task of quick) {
        const type = toFormType(task.recordType)
        if (type) ids.push((await quickSave(task, type)).id)
      }
    } catch (caught) {
      complete = false
      if (hasCode(caught, 'medication_to_confirm')) {
        // Quem confirma é o formulário, com o aviso à vista.
        unsaved = quick[ids.length]
        notice = errorMessage(caught)
      } else setError(errorMessage(caught))
    }
    if (ids.length) {
      const message =
        ids.length === 1
          ? `Registrado: ${quick[0].title}`
          : `${ids.length} registradas`
      setLast({ ids, message, slot: complete ? slot : undefined })
    }
    onChange()
    if (unsaved) fill(unsaved, notice)
    setTimeout(() => setLocked(false), ids.length ? LOCK_MS : 0)
  }

  return {
    selection,
    choosingType,
    error,
    last,
    locked,
    follow,
    save,
    addTask,
    remove,
    undo,
    forgetLast: () => setLast(null),
    open,
    fill,
    openRecord,
    skip,
    check,
    close,
    chooseType: () => {
      setSelection(null)
      setChoosingType(true)
    },
    selectType: (type: FormType) => setSelection({ type, step: 'form' }),
    // Um entre os registros da mesma dose.
    pick: (record: CareRecord, switched = false) => {
      const skipping = isSkipped(record) !== switched
      const step = skipping ? 'skip' : 'form'
      setSelection((current) => current && { ...current, record, step })
    },
    changeStep: (step: Step) =>
      setSelection((current) => current && { ...current, step }),
  }
}

export type DayRecording = ReturnType<typeof useDayRecording>
