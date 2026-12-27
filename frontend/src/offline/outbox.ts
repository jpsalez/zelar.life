import { getCurrentUser } from '../api/session.ts'
import { isOwned, readAll, update } from './db.ts'

// O item da caixa de saída (spec 15), com o que esta entrega usa.
export type OutboxItem = {
  id: string // nasce no toque; o reenvio repete e o servidor não duplica
  patientId: string
  kind:
    | 'emergency'
    | 'record'
    | 'assistant_message'
    | 'supply'
    | 'shift' // início (criação) e fim com a passagem (`update`)
    | 'audio' // vai pela rota própria
  operation?: 'update' | 'delete' // sem ela, é uma criação
  dependsOn?: string // o envio que precisa ser aceito antes deste
  title: string // o que a lista de envios mostra
  payload: unknown // o mesmo corpo da API
  occurredAt: string // hora do fato
  createdAt: string // hora do lançamento no aparelho
  status: 'queued' | 'rejected' | 'awaitingConfirmation'
  // `current`: em `conflict`, o que ficou gravado no servidor.
  rejection?: { code: string; message: string; current?: unknown }
  tried?: boolean // já saiu um pedido: o servidor pode ter gravado
  failures?: number // vezes em que o servidor falhou com ele
}

// Depois disso ele não segura mais os outros e pode ser descartado.
export const isStuck = ({ status, failures = 0 }: OutboxItem) =>
  status === 'queued' && failures >= 3

// Sempre um objeto novo a cada mudança; `items` só muda quando a fila muda.
type Outbox = {
  items: OutboxItem[]
  sending: boolean
  notice: string // o que a última sincronização tem a dizer
  syncedAt: string // "HH:mm" do último envio que deu certo
}

const channel = new BroadcastChannel('zelar-outbox')
const listeners = new Set<() => void>()
let outbox: Outbox = { items: [], sending: false, notice: '', syncedAt: '' }
let loading: Promise<void> = Promise.resolve()

export const getOutbox = () => outbox

export function subscribeOutbox(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

function set(changes: Partial<Outbox>) {
  outbox = { ...outbox, ...changes }
  listeners.forEach((listener) => listener())
}

export const setSending = (sending: boolean) => set({ sending })
export const setNotice = (notice: string) => set({ notice })
export const setSynced = (syncedAt: string) => set({ syncedAt })

// A emergência que nasce de uma mensagem tem o id dela: a chave leva o tipo.
export const keyOf = ({ kind, id }: Pick<OutboxItem, 'kind' | 'id'>) =>
  `${kind}:${id}`

// A ordem é a do lançamento (spec 15); o id nasce antes, ao abrir o formulário.
const inOrder = (items: OutboxItem[]) =>
  items.sort(
    (a, b) =>
      a.createdAt.localeCompare(b.createdAt) || a.id.localeCompare(b.id),
  )

// Leituras e escritas da fila, uma de cada vez: uma leitura que começou antes
// não pode desfazer na memória o que foi gravado depois.
let turn: Promise<unknown> = Promise.resolve()

function oneAtATime<T>(work: () => Promise<T>) {
  const done = turn.then(work)
  turn = done.catch(() => {})
  return done
}

export function loadOutbox() {
  loading = oneAtATime(async () => {
    const items = (await isOwned()) ? await readAll<OutboxItem>('outbox') : []
    set({ items: inOrder(items) })
  })
  return loading
}

// Quem junta a fila ao que o servidor mandou espera a primeira leitura.
export const whenLoaded = () => loading.catch(() => {})

channel.onmessage = () => void loadOutbox()

const writeFailure = (error: unknown) =>
  new Error(
    error instanceof DOMException && error.name === 'QuotaExceededError'
      ? 'Sem espaço no aparelho. Libere espaço para registrar.'
      : 'Não deu para guardar neste aparelho. Tente de novo.',
  )

type Change = (current?: OutboxItem) => OutboxItem | undefined

// Troca cada item (`undefined` tira da fila) a partir do que está guardado, e
// não do que a memória tem: outra aba pode tê-lo mudado. Quem começou um envio
// passa a conta com que começou, para nada de uma conta ser gravado em outra.
// Devolve os que ficaram.
export const changeItems = (
  items: Pick<OutboxItem, 'kind' | 'id'>[],
  change: Change,
  userId = getCurrentUser()?.id,
) =>
  oneAtATime(async () => {
    if (!(await isOwned()) || getCurrentUser()?.id !== userId) {
      throw new Error('A conta mudou. Tente de novo.')
    }
    const keys = items.map(keyOf)
    const kept = await Promise.all(
      keys.map((key) => update('outbox', key, change)),
    ).catch((error) => {
      throw writeFailure(error)
    })
    const left = kept.filter((item) => item !== undefined)
    const others = outbox.items.filter((item) => !keys.includes(keyOf(item)))
    set({ items: inOrder([...others, ...left]) })
    // As outras abas leem de novo.
    channel.postMessage('changed')
    return left
  })

// Grava antes de qualquer tentativa de envio.
export const putItem = (item: OutboxItem) => changeItems([item], () => item)

export const dropItems = (items: OutboxItem[]) =>
  changeItems(items, () => undefined)

export const findItem = (kind: OutboxItem['kind'], id: string) =>
  outbox.items.find((item) => item.kind === kind && item.id === id)

export const queuedItems = () =>
  outbox.items.filter(({ status }) => status === 'queued')
