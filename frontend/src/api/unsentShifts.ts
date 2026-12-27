import { isOnline } from '../offline/network.ts'
import {
  changeItems,
  findItem,
  type OutboxItem,
  putItem,
  queuedItems,
} from '../offline/outbox.ts'
import { remember } from '../offline/reads.ts'
import { flush } from '../offline/sender.ts'
import { newId } from '../utils/id.ts'
import { NetworkError } from './errors.ts'
import { type Handoff, type HandoffInput, postShiftEnd } from './handoff.ts'
import { withIntent } from './intent.ts'

export const ACTIVE_SHIFT = '/me/shifts/active'

// O turno iniciado sem internet é conhecido no aparelho pelo id do início, mesmo
// depois de o servidor o juntar a um turno da escala, que tem outro.
const ALIAS = 'zelar-shift-alias'

export type QueuedStart = { id: string; startedAt: string; createdAt: string }
export type QueuedEnd = {
  id: string // do turno
  endedAt: string
  createdAt: string
  handoff: HandoffInput & { id: string }
}
export type QueuedAudio = {
  shiftId: string
  seconds: number
  createdAt: string
  blob: Blob
}

// O último início ou fim que ainda não chegou ao servidor.
export const queuedShift = () =>
  queuedItems()
    .filter(({ kind }) => kind === 'shift')
    .at(-1)

export function localShiftId(id: string, startedAt: string) {
  const alias: Partial<QueuedStart> = JSON.parse(
    localStorage.getItem(ALIAS) ?? '{}',
  )
  const same = Date.parse(alias.startedAt ?? '') === Date.parse(startedAt)
  return same && alias.id ? alias.id : id
}

// Vai direto só com a fila vazia: o que foi feito antes sai antes. Sem isso, ou
// sem rede, entra na fila e devolve `null`.
async function sendOrKeep<T>(send: () => Promise<T>, item: OutboxItem) {
  if (isOnline() && (await flush())) {
    try {
      return await send()
    } catch (error) {
      if (!(error instanceof NetworkError)) throw error
      item.tried = true
    }
  }
  await putItem(item)
  void flush()
  return null
}

export async function sendStart<T>(
  patientId: string,
  body: QueuedStart,
  send: () => Promise<T>,
) {
  const sent = await sendOrKeep(send, {
    id: body.id,
    patientId,
    kind: 'shift',
    title: 'Início do turno',
    payload: body,
    occurredAt: body.startedAt,
    createdAt: body.createdAt,
    status: 'queued',
  })
  if (!sent) localStorage.setItem(ALIAS, JSON.stringify(body))
  return sent
}

// O turno da própria pessoa: o fim e a passagem podem esperar a rede.
export const endShift = (
  patientId: string,
  shiftId: string,
  input: HandoffInput,
) =>
  withIntent(`end:${shiftId}`, async (id) => {
    // Só o id se repete: o fim é o deste toque, depois do que veio antes dele.
    const at = new Date().toISOString()
    const body: QueuedEnd = {
      id: shiftId,
      endedAt: at,
      createdAt: at,
      handoff: { id, ...input },
    }
    const sent = await sendOrKeep<{
      handoff: Handoff | null
      queuedAt?: string
    }>(() => postShiftEnd(patientId, body), {
      id,
      patientId,
      kind: 'shift',
      operation: 'update',
      dependsOn: findItem('shift', shiftId)?.id,
      title: 'Fim do turno e passagem',
      payload: body,
      occurredAt: at,
      createdAt: at,
      status: 'queued',
    })
    if (sent) await remember(ACTIVE_SHIFT, undefined)
    return sent ?? { handoff: null, queuedAt: at }
  })

// O áudio passa sempre pela fila: fica no aparelho até o servidor receber.
export async function keepAudio(
  patientId: string,
  shiftId: string,
  blob: Blob,
  seconds: number,
) {
  const createdAt = new Date().toISOString()
  await putItem({
    id: newId(),
    patientId,
    kind: 'audio',
    dependsOn: findItem('shift', shiftId)?.id,
    title: 'Áudio da passagem',
    payload: { shiftId, seconds, createdAt, blob } satisfies QueuedAudio,
    occurredAt: createdAt,
    createdAt,
    status: 'queued',
  })
  void flush()
}

// A exclusão vai para a fila do envio e só sai dela com o servidor sem o áudio.
export async function removeAudio(
  patientId: string,
  shiftId: string,
  id: string,
) {
  await changeItems([{ kind: 'audio', id }], (current) => {
    // Nunca saiu do aparelho, ou o servidor não o aceitou: basta apagar aqui.
    const local = current && !current.operation
    if (local && (!current.tried || current.status === 'rejected')) {
      return undefined
    }
    const createdAt = current?.createdAt ?? new Date().toISOString()
    return {
      id,
      patientId,
      kind: 'audio',
      operation: 'delete',
      dependsOn: current?.dependsOn,
      title: 'Exclusão de áudio',
      payload: { shiftId },
      occurredAt: createdAt,
      createdAt,
      status: 'queued',
    }
  })
  void flush()
}
