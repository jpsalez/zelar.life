import {
  changeItems,
  dropItems,
  findItem,
  getOutbox,
  loadOutbox,
  type OutboxItem,
  putItem,
} from '../offline/outbox.ts'
import { flush, SENDING } from '../offline/sender.ts'
import { toISODate } from '../utils/date.ts'
import { hasCode } from './errors.ts'
import { inTurn } from './lock.ts'
import {
  type AsNeededState,
  type CareRecord,
  type ExtraRecord,
  getRecord,
  type RecordDraft,
  undoOnServer,
} from './records.ts'
import { getCurrentUser } from './session.ts'

type Body = RecordDraft & { createdAt: string }

const ALREADY_SENT = 'Este registro já foi enviado. Abra de novo para corrigir.'

const bodyOf = ({ payload }: OutboxItem) => payload as Body

// O registro como a tela o mostra enquanto espera o envio. "Fora do turno" e
// as outras marcas só o servidor sabe.
function toRecord(item: OutboxItem): CareRecord {
  const body = bodyOf(item)
  const { id, taskId, status, reason, at, createdAt, note, data } = body
  return {
    id,
    patientId: item.patientId,
    taskId,
    status,
    reason,
    at,
    createdAt,
    note,
    overLimitReason: body.overLimitReason,
    data,
    by: { name: getCurrentUser()?.name ?? '', via: 'form' },
    offShift: false,
    byFamily: false,
    version: 0,
    corrections: [],
    unsent: true,
  }
}

const unsentItems = (patientId: string) =>
  getOutbox().items.filter(
    (item) =>
      item.kind === 'record' &&
      item.patientId === patientId &&
      item.status === 'queued',
  )

// O id de uma tarefa com horário tem três partes: item, dia e hora.
const isScheduled = (taskId?: string) => taskId?.split('|').length === 3

// O registro à espera de envio de uma tarefa com horário.
export function unsentRecordOf(patientId: string, taskId: string) {
  const item =
    isScheduled(taskId) &&
    unsentItems(patientId).find((queued) => bodyOf(queued).taskId === taskId)
  return item ? toRecord(item) : undefined
}

const DAY_MS = 86_400_000

// "Se necessário": o que espera envio também conta para o máximo e o intervalo.
export function withUnsentDoses(
  patientId: string,
  taskId: string, // "item|dia"
  state: AsNeededState,
): AsNeededState {
  const item = taskId.split('|')[0]
  const taken = unsentItems(patientId)
    .map(bodyOf)
    .filter(
      (body) =>
        !isScheduled(body.taskId) &&
        body.taskId?.startsWith(`${item}|`) &&
        (body.status === 'done' || body.status === 'partial') &&
        Date.parse(body.at) > Date.now() - DAY_MS,
    )
  if (taken.length === 0) return state
  const interval = state.minIntervalHours * 3_600_000
  const next = Math.max(
    Date.parse(state.availableFrom ?? '') || 0,
    ...taken.map(({ at }) => Date.parse(at) + interval),
  )
  return {
    ...state,
    takenLast24h: state.takenLast24h + taken.length,
    availableFrom: new Date(next).toISOString(),
  }
}

// Os que ficam fora da régua: avulsos e "se necessário".
export const unsentExtras = (patientId: string, date: string): ExtraRecord[] =>
  unsentItems(patientId)
    .filter((item) => {
      const { taskId, at } = bodyOf(item)
      return !isScheduled(taskId) && toISODate(new Date(at)) === date
    })
    .map((item) => ({ record: toRecord(item), taskTitle: item.title }))

// `tried`: já saiu um pedido com este registro e a resposta se perdeu.
export async function keepRecord(
  patientId: string,
  body: Body,
  title: string,
  tried = false,
) {
  const item: OutboxItem = {
    id: body.id,
    patientId,
    kind: 'record',
    title,
    payload: body,
    occurredAt: body.at,
    createdAt: body.createdAt,
    status: 'queued',
    tried,
  }
  await putItem(item)
  void flush()
  return toRecord(item)
}

type Edit = (item: OutboxItem) => OutboxItem | undefined

// Mexe no item que espera envio. `force` vale também para o já tentado.
async function editUnsent(recordId: string, edit: Edit, force = false) {
  let state: 'absent' | 'tried' | 'edited' = 'absent'
  await changeItems([{ kind: 'record', id: recordId }], (item) => {
    if (item?.status !== 'queued') return item
    state = item.tried && !force ? 'tried' : 'edited'
    return state === 'edited' ? edit(item) : item
  })
  return state as 'absent' | 'tried' | 'edited'
}

// Corrigir ou desfazer o que nunca saiu do aparelho mexe só na fila. Depois
// de uma tentativa o servidor pode ter gravado sem a resposta chegar: aí quem
// decide é ele, com o envio parado (a vez é a mesma da fila, em qualquer aba).
// Diz onde o registro estava; `absent` é fora da fila.
async function settle(
  recordId: string,
  edit: Edit,
  onServer: (item: OutboxItem) => Promise<unknown>,
) {
  const state = await editUnsent(recordId, edit)
  if (state === 'edited') void flush()
  if (state !== 'tried') return state
  return inTurn(SENDING, async () => {
    await loadOutbox()
    const item = findItem('record', recordId)
    if (item?.status !== 'queued') return 'absent'
    try {
      await onServer(item)
    } catch (error) {
      // Não chegou: vale o que a fila tem.
      if (!hasCode(error, 'not_found')) throw error
      await editUnsent(recordId, edit, true)
      void flush()
      return 'edited'
    }
    await dropItems([item])
    return 'sent'
  })
}

export async function changeUnsent(recordId: string, draft: RecordDraft) {
  const state = await settle(
    recordId,
    (item) => {
      const { id, createdAt, planVersion } = bodyOf(item)
      const payload: Body = {
        ...draft,
        id,
        createdAt,
        planVersion,
        correctionReason: undefined,
      }
      // O remédio fora do plano dá nome ao registro.
      const name = draft.data.type === 'medication' && draft.data.name?.trim()
      return {
        ...item,
        title: name || item.title,
        payload,
        occurredAt: draft.at,
      }
    },
    ({ patientId }) => getRecord(patientId, recordId),
  )
  // Já gravado, corrigir pede o motivo, que o formulário aberto não tem.
  if (state === 'sent') throw new Error(ALREADY_SENT)
  return state === 'edited'
}

export async function dropUnsent(recordId: string) {
  const state = await settle(
    recordId,
    () => undefined,
    ({ patientId }) => undoOnServer(patientId, recordId),
  )
  return state !== 'absent'
}
