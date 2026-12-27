import { ApiError, isRefusal } from '../api/errors.ts'
import { deleteAudio, uploadAudio } from '../api/handoff.ts'
import { api, hasCode } from '../api/http.ts'
import { inTurn } from '../api/lock.ts'
import { getCurrentUser } from '../api/session.ts'
import {
  ACTIVE_SHIFT,
  type QueuedAudio,
  type QueuedEnd,
  type QueuedStart,
} from '../api/unsentShifts.ts'
import { clockNow, formatClock } from '../utils/date.ts'
import {
  changeItems,
  findItem,
  isStuck,
  keyOf,
  loadOutbox,
  type OutboxItem,
  queuedItems,
  setNotice,
  setSending,
  setSynced,
} from './outbox.ts'
import { forgetDayReads, remember } from './reads.ts'

type Result = {
  id: string
  outcome: 'accepted' | 'duplicate' | 'flagged' | 'rejected'
  code?: string
  message?: string
  current?: unknown
}

const BATCH = 100 // o máximo que o servidor aceita por pedido
const RETRY_MS = [5_000, 15_000, 60_000, 300_000]
const UNAVAILABLE = [502, 503, 504] // o servidor fora do ar, e não o item
const TIMEOUT_MS = 30_000 // servidor mudo não prende a fila nem a vez
export const SENDING = 'zelar-outbox' // a vez de enviar, uma aba por vez

// As regras de envio, todas daqui até `nextBatch`:
// - três filas que não esperam uma pela outra: emergência, áudio e o resto;
// - em cada uma, a ordem é a do lançamento (spec 15);
// - o fim de um turno espera os áudios dele, e os inícios e fins seguintes
//   esperam junto;
// - quem depende de outro envio espera por ele;
// - o que o servidor falha em processar várias vezes (`isStuck`) vai sozinho e
//   não segura os outros. Emergência nunca segura outra.
const LANES = ['emergency', 'records', 'audio'] as const
type Lane = (typeof LANES)[number]

const laneOf = ({ kind }: OutboxItem): Lane =>
  kind === 'emergency' || kind === 'audio' ? kind : 'records'

const isShiftEndWaitingAudio = (item: OutboxItem, queued: OutboxItem[]) =>
  item.kind === 'shift' &&
  item.operation === 'update' &&
  queued.some(
    ({ kind, payload }) =>
      kind === 'audio' &&
      (payload as QueuedAudio).shiftId === (item.payload as QueuedEnd).id,
  )

function isHeld(item: OutboxItem, queued: OutboxItem[]): boolean {
  if (isShiftEndWaitingAudio(item, queued)) return true
  const dependency = queued.find(
    (other) => other !== item && other.id === item.dependsOn,
  )
  if (
    dependency &&
    (isStuck(dependency) ||
      laneOf(dependency) !== laneOf(item) ||
      isHeld(dependency, queued))
  ) {
    return true
  }
  if (item.kind !== 'shift') return false
  return queued
    .slice(0, queued.indexOf(item))
    .some(
      (other) =>
        other.kind === 'shift' && (isStuck(other) || isHeld(other, queued)),
    )
}

// O próximo pedido da fila. `failing`: os que já falharam nesta passada.
function nextBatch(lane: Lane, failing: Set<string>) {
  const queued = queuedItems()
  const ready = queued.filter(
    (item) =>
      laneOf(item) === lane &&
      !failing.has(keyOf(item)) &&
      !isHeld(item, queued),
  )
  const stuck = ready.findIndex(isStuck)
  if (lane !== 'records' || stuck === 0) return ready.slice(0, 1)
  return ready.slice(0, stuck < 0 ? BATCH : Math.min(stuck, BATCH))
}

const running = new Map<Lane, Promise<void>>()
const wanted = new Set<Lane>() // pediram outra volta enquanto rodavam
let failures = 0
let retry: ReturnType<typeof setTimeout>
let emergencyRetry: ReturnType<typeof setTimeout>

// Envia a fila. Devolve `false` se ficou algo para a próxima tentativa.
export async function flush() {
  clearTimeout(retry)
  const userId = getCurrentUser()?.id
  // Sem rede não há tentativa: reconectar chama de novo (`start.ts`).
  if (!userId || !navigator.onLine) return false
  if (queuedItems().length === 0) return true
  void flushEmergencies()
  void run('records', userId)
  void run('audio', userId)
  while (running.size) await Promise.all(running.values())
  const waiting = queuedItems()
  if (waiting.length === 0) {
    failures = 0
    setSynced(clockNow())
    return true
  }
  const step = Math.min(failures, RETRY_MS.length - 1)
  failures += 1
  clearTimeout(retry)
  retry = setTimeout(flush, RETRY_MS[step])
  return false
}

// Repete no próprio ritmo: não espera um áudio lento nem o recuo das outras.
async function flushEmergencies() {
  clearTimeout(emergencyRetry)
  const userId = getCurrentUser()?.id
  if (!userId || !navigator.onLine) return
  await run('emergency', userId)
  if (!queuedItems().some(({ kind }) => kind === 'emergency')) return
  clearTimeout(emergencyRetry)
  emergencyRetry = setTimeout(flushEmergencies, RETRY_MS[0])
}

function run(lane: Lane, userId: string) {
  wanted.add(lane)
  let pass = running.get(lane)
  if (pass) return pass
  pass = (async () => {
    try {
      while (wanted.delete(lane)) await drain(lane, userId)
    } catch (error) {
      // O que ficou na fila volta a ser tentado, com a espera crescente.
      if (hasCode(error, 'app_outdated'))
        setNotice('Atualize o app para enviar.')
    } finally {
      running.delete(lane)
      setSending(running.size > 0)
    }
  })()
  running.set(lane, pass)
  setSending(true)
  return pass
}

async function drain(lane: Lane, userId: string) {
  const failing = new Set<string>()
  const turn = lane === 'records' ? SENDING : `${SENDING}-${lane}`
  let hasMore = true
  while (hasMore) {
    hasMore = await inTurn(turn, () => sendNext(lane, userId, failing))
  }
}

// O que saiu de uma fila pode ter destravado outra. Só quando algo saiu: duas
// filas que falham se acordariam sem parar.
function wakeOthers(lane: Lane, userId: string) {
  for (const other of LANES) if (other !== lane) void run(other, userId)
}

async function sendNext(lane: Lane, userId: string, failing: Set<string>) {
  // Outra aba pode ter enviado enquanto esta esperava a vez.
  await loadOutbox()
  const batch = nextBatch(lane, failing)
  if (batch.length === 0) return false
  const orphans = batch.filter(
    ({ dependsOn }) =>
      findItem('shift', dependsOn ?? '')?.status === 'rejected',
  )
  for (const item of orphans) {
    const message = 'O início deste turno não foi aceito.'
    await reject(item, userId, 'dependency_rejected', message)
  }
  if (orphans.length) {
    wakeOthers(lane, userId)
    return true
  }
  const faulty = await send(lane, batch, userId)
  if (faulty.length < batch.length) wakeOthers(lane, userId)
  if (faulty.length === 0) return true
  const counted = await changeItems(
    faulty,
    (item) => item && { ...item, failures: (item.failures ?? 0) + 1 },
    userId,
  )
  if (lane !== 'emergency' && !counted.every(isStuck)) {
    throw new Error('O servidor falhou em parte da fila.')
  }
  // Se falhou o lote inteiro, cada um é tentado sozinho já em seguida.
  if (faulty.length < batch.length || batch.length === 1) {
    for (const item of faulty) failing.add(keyOf(item))
  }
  return true
}

// Devolve os que o servidor não conseguiu processar. Sem rede ou sem sessão não
// é falha deles: interrompe a passada.
async function send(lane: Lane, batch: OutboxItem[], userId: string) {
  try {
    if (lane === 'records') return await sendBatch(batch, userId)
    const sendOne = lane === 'emergency' ? sendEmergency : sendAudio
    await sendOne(batch[0], userId)
    return []
  } catch (error) {
    const itemFault =
      error instanceof ApiError &&
      (error.status >= 500 || isRefusal(error)) &&
      !UNAVAILABLE.includes(error.status)
    if (!itemFault) throw error
    return batch
  }
}

async function sendAudio(queued: OutboxItem, userId: string) {
  const [item] = await markTried([queued], userId)
  if (!item) return
  const { shiftId, ...audio } = item.payload as QueuedAudio
  // Excluído durante o envio: o pedido de exclusão fica na fila.
  const isSame = (current: OutboxItem) => current.operation === item.operation
  try {
    if (item.operation === 'delete') {
      await deleteAudio(item.patientId, shiftId, item.id)
    } else {
      await uploadAudio(item.patientId, shiftId, { id: item.id, ...audio })
    }
  } catch (error) {
    const gone = item.operation === 'delete' && hasCode(error, 'not_found')
    if (!gone) {
      if (!isRefusal(error)) throw error
      await reject(item, userId, error.code, error.message)
      return
    }
  }
  await changeItems(
    [item],
    (current) => (current && isSame(current) ? undefined : current),
    userId,
  )
}

// Sem isto, abrir o app sem rede traria o turno de antes do envio.
async function rememberShifts(accepted: OutboxItem[]) {
  for (const { kind, operation, id, patientId, payload } of accepted) {
    if (kind !== 'shift') continue
    const { startedAt } = payload as QueuedStart
    const shift = operation ? undefined : { id, patientId, startedAt }
    await remember(ACTIVE_SHIFT, shift)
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
      current && current.operation === item.operation
        ? {
            ...current,
            status: 'rejected',
            rejection: { code, message, current: saved },
          }
        : current,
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
  if (batch.length === 0) return []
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
  await rememberShifts(accepted)
  await changeItems(accepted, () => undefined, userId)
  // Falha do servidor não é recusa: o item fica na fila. O que dependia dele
  // espera junto.
  const failed = batch.filter((item) => {
    const result = resultOf(item)
    return !result || result.code === 'internal_error'
  })
  for (const item of batch) {
    const { outcome, code, message, current } = resultOf(item) ?? {}
    const waits =
      failed.includes(item) ||
      (code === 'dependency_rejected' &&
        failed.some(({ id }) => id === item.dependsOn))
    if (outcome !== 'rejected' || waits) continue
    await reject(item, userId, code, message, current)
  }
  return failed
}
