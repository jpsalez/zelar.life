import { isRefusal } from '../api/errors.ts'
import { api, hasCode } from '../api/http.ts'
import { inTurn } from '../api/lock.ts'
import { getCurrentUser } from '../api/session.ts'
import { clockNow, formatClock } from '../utils/date.ts'
import {
  changeItems,
  loadOutbox,
  type OutboxItem,
  queuedItems,
  setNotice,
  setSending,
  setSynced,
} from './outbox.ts'
import { forgetDayReads } from './reads.ts'

type Result = {
  id: string
  outcome: 'accepted' | 'duplicate' | 'flagged' | 'rejected'
  code?: string
  message?: string
  current?: unknown
}

const BATCH = 100 // o máximo que o servidor aceita por pedido
const RETRY_MS = [5_000, 15_000, 60_000, 300_000]
const TIMEOUT_MS = 30_000 // servidor mudo não prende a fila nem a vez
export const SENDING = 'zelar-outbox' // a vez de enviar, uma aba por vez

let flushing: Promise<boolean> | null = null
let failures = 0
let retry: ReturnType<typeof setTimeout>

// Envia a fila. Devolve `false` se ficou algo para a próxima tentativa.
export function flush() {
  flushing ??= send().finally(() => {
    flushing = null
  })
  return flushing
}

async function send() {
  clearTimeout(retry)
  const userId = getCurrentUser()?.id
  // Sem rede não há tentativa: reconectar chama de novo (`start.ts`).
  if (!userId || !navigator.onLine) return false
  if (queuedItems().length === 0) return true
  setSending(true)
  try {
    // O que entrou na fila durante um envio sai em seguida.
    do await inTurn(SENDING, () => sendQueued(userId))
    while (queuedItems().length > 0)
    failures = 0
    setSynced(clockNow())
    return true
  } catch (error) {
    if (hasCode(error, 'app_outdated')) setNotice('Atualize o app para enviar.')
    const delay = RETRY_MS[Math.min(failures, RETRY_MS.length - 1)]
    failures += 1
    retry = setTimeout(flush, delay)
    return false
  } finally {
    setSending(false)
  }
}

// Emergência primeiro; o resto, na ordem em que foi criado (spec 15).
async function sendQueued(userId: string) {
  // Outra aba pode ter enviado enquanto esta esperava a vez.
  await loadOutbox()
  const queued = queuedItems()
  const emergencies = queued.filter(({ kind }) => kind === 'emergency')
  for (const item of emergencies) await sendEmergency(item, userId)
  const rest = queued.filter(({ kind }) => kind !== 'emergency')
  for (let start = 0; start < rest.length; start += BATCH) {
    await sendBatch(rest.slice(start, start + BATCH), userId)
  }
}

// O que vai é o que está guardado na hora de marcar: daí em diante, desfazer
// ou corrigir pergunta ao servidor (`unsentRecords.ts`).
const markTried = (items: OutboxItem[], userId: string) =>
  changeItems(
    items,
    (item) => (item?.status === 'queued' ? { ...item, tried: true } : item),
    userId,
  ).then((kept) => kept.filter(({ status }) => status === 'queued'))

const post = <T>(
  path: string,
  body: unknown,
  userId: string,
  deviceTime = false,
) => {
  if (getCurrentUser()?.id !== userId) throw new Error('A conta mudou.')
  return api<T>(path, {
    method: 'POST',
    body,
    deviceTime,
    signal: AbortSignal.timeout(TIMEOUT_MS),
  })
}

const reject = (
  item: OutboxItem,
  userId: string,
  code = 'unknown',
  message = '',
  saved?: unknown, // em `conflict`, o que o servidor tem gravado
) =>
  changeItems(
    [item],
    (current) =>
      current && {
        ...current,
        status: 'rejected',
        rejection: { code, message, current: saved },
      },
    userId,
  )

const sameContent = (a: OutboxItem, b: OutboxItem) =>
  JSON.stringify(a.payload) === JSON.stringify(b.payload)

async function sendEmergency(queued: OutboxItem, userId: string) {
  const [item] = await markTried([queued], userId)
  if (!item) return
  try {
    const path = `/patients/${item.patientId}/emergencies`
    await post(path, item.payload, userId, true)
  } catch (error) {
    if (!isRefusal(error)) throw error
    await reject(item, userId, error.code, error.message)
    return
  }
  // Encerrada no aparelho durante o envio: fica, e o reenvio leva o
  // encerramento.
  await changeItems(
    [item],
    (current) => (current && sameContent(current, item) ? undefined : current),
    userId,
  )
  const at = formatClock(new Date(item.occurredAt))
  const { closed } = item.payload as { closed?: { outcome: string } }
  setNotice(
    closed?.outcome === 'mistake'
      ? `Emergência das ${at} encerrada como engano. A família foi avisada.`
      : `Emergência às ${at}, enviada às ${clockNow()}.`,
  )
}

async function sendBatch(queued: OutboxItem[], userId: string) {
  const batch = await markTried(queued, userId)
  if (batch.length === 0) return
  const { results } = await post<{ results: Result[] }>(
    '/sync/outbox',
    {
      sentAt: new Date().toISOString(),
      items: batch.map(
        ({ id, patientId, kind, operation, dependsOn, payload }) => ({
          id,
          patientId,
          kind,
          operation: operation ?? 'create',
          dependsOn,
          payload,
        }),
      ),
    },
    userId,
  )
  const resultOf = ({ id }: OutboxItem) =>
    results.find((result) => result.id === id)
  const accepted = batch.filter((item) => {
    const outcome = resultOf(item)?.outcome
    return outcome && outcome !== 'rejected'
  })
  // O que foi aceito muda o dia: as cópias guardadas dele deixam de valer.
  await forgetDayReads(accepted.map(({ patientId }) => patientId))
  await changeItems(accepted, () => undefined, userId)
  // Falha do servidor não é recusa: o item fica na fila e volta a ser tentado,
  // com a espera crescente. O que dependia dele espera junto.
  const isTemporary = (item?: OutboxItem): boolean => {
    if (!item) return false
    const result = resultOf(item)
    if (!result) return true
    if (result.outcome !== 'rejected') return false
    if (result.code === 'internal_error') return true
    return (
      result.code === 'dependency_rejected' &&
      isTemporary(batch.find(({ id }) => id === item.dependsOn))
    )
  }
  for (const item of batch) {
    const { outcome, code, message, current } = resultOf(item) ?? {}
    if (outcome !== 'rejected' || isTemporary(item)) continue
    await reject(item, userId, code, message, current)
  }
  if (batch.some(isTemporary)) {
    throw new Error('O servidor falhou em parte da fila.')
  }
}
