import { isOnline } from '../offline/network.ts'
import {
  changeItems,
  findItem,
  getOutbox,
  type OutboxItem,
  putItem,
  queuedItems,
  whenLoaded,
} from '../offline/outbox.ts'
import { flush } from '../offline/sender.ts'
import { NetworkError } from './errors.ts'
import { api } from './http.ts'
import { createOnce, withIntent } from './intent.ts'
import { getCurrentUser } from './session.ts'
import { NEEDS_INTERNET } from './transport.ts'

export type Claim = { id: string; name: string; at: string }

export type Supply = {
  id: string // criado no aparelho
  patientId: string
  title: string
  quantity?: string // texto livre ("2 pacotes")
  notes?: string
  urgent: boolean
  medicationId?: string // veio de "Está acabando"
  status: 'open' | 'claimed' | 'done' | 'removed'
  claimedBy?: Claim // continua depois de "Chegou"
  doneBy?: Claim
  createdBy: { id: string; name: string; via: 'form' | 'assistant' }
  createdAt: string
  version: number
  alreadyListed?: boolean // só na resposta da criação: o nome já estava na lista
  unsent?: boolean // só neste aparelho: aguardando envio
}

export type SupplyDraft = Pick<
  Supply,
  'title' | 'quantity' | 'notes' | 'urgent' | 'medicationId'
>

type Step = { id: string; action: 'claim' | 'complete'; at: string }

const path = (patientId: string, id = '') =>
  `/patients/${patientId}/supplies${id && `/${id}`}`

// Como o servidor compara os nomes: sem maiúscula, acento e espaço a mais.
const nameKey = (title: string) =>
  title
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .toLowerCase()
    .trim()
    .replace(/\s+/g, ' ')

const isWaiting = ({ status }: Supply) => status !== 'done'

// A ordem da lista do servidor: o que falta primeiro (urgentes antes, depois
// os mais antigos); os concluídos ficam como vieram.
function inOrder(supplies: Supply[]) {
  const rank = (supply: Supply) => (isWaiting(supply) ? 0 : 1)
  return supplies.toSorted(
    (a, b) =>
      rank(a) - rank(b) ||
      (isWaiting(a)
        ? Number(b.urgent) - Number(a.urgent) ||
          a.createdAt.localeCompare(b.createdAt)
        : 0),
  )
}

function byMe(at: string): Claim {
  const user = getCurrentUser()
  return { id: user?.id ?? '', name: user?.name ?? '', at }
}

// O item novo como a tela o mostra enquanto espera o envio.
function toSupply({ patientId, payload }: OutboxItem): Supply {
  const draft = payload as SupplyDraft & { id: string; createdAt: string }
  return {
    ...draft,
    patientId,
    status: 'open',
    createdBy: { ...byMe(draft.createdAt), via: 'form' },
    version: 0,
    unsent: true,
  }
}

const stepped = (supply: Supply, { action, at }: Step): Supply =>
  action === 'claim'
    ? { ...supply, status: 'claimed', claimedBy: byMe(at), unsent: true }
    : { ...supply, status: 'done', doneBy: byMe(at), unsent: true }

const queuedOf = (patientId: string) =>
  getOutbox().items.filter(
    (item) =>
      item.kind === 'supply' &&
      item.patientId === patientId &&
      item.status === 'queued',
  )

// Junta à lista o que espera envio: o item novo (o de nome repetido não
// aparece: o servidor o junta ao que existe) e o "Eu compro" ou "Chegou".
function withUnsent(patientId: string, supplies: Supply[]) {
  const shown = [...supplies]
  for (const item of queuedOf(patientId)) {
    if (item.operation) {
      const step = item.payload as Step
      const index = shown.findIndex(({ id }) => id === step.id)
      if (index >= 0) shown[index] = stepped(shown[index], step)
      continue
    }
    const added = toSupply(item)
    const listed = shown.some(
      (supply) =>
        supply.id === added.id ||
        (isWaiting(supply) && nameKey(supply.title) === nameKey(added.title)),
    )
    if (!listed) shown.push(added)
  }
  return inOrder(shown)
}

// Os que faltam e os concluídos dos últimos 7 dias. Sem rede, vale a lista
// guardada no aparelho.
export async function getSupplies(patientId: string) {
  const supplies = await api<Supply[]>(path(patientId))
  await whenLoaded()
  return withUnsent(patientId, supplies)
}

// Sem rede, ou com a fila ainda por sair, a escrita entra na fila e a função
// devolve `undefined`. `tried`: saiu um pedido e a resposta se perdeu.
async function sendOrKeep(item: OutboxItem, send: () => Promise<Supply>) {
  const keep = async (tried: boolean) => {
    await putItem({ ...item, tried })
    void flush()
    return undefined
  }
  if (!isOnline() || queuedItems().length > 0) return keep(false)
  try {
    return await send()
  } catch (error) {
    if (!(error instanceof NetworkError)) throw error
    return keep(true)
  }
}

// O item que a lista guardada já tem com o nome do que acabou de entrar na
// fila: o servidor vai juntar os dois.
async function listedTwin(patientId: string, id: string, title: string) {
  const supplies = await getSupplies(patientId).catch(() => [])
  const twin = supplies.find(
    (supply) =>
      supply.id !== id &&
      isWaiting(supply) &&
      nameKey(supply.title) === nameKey(title),
  )
  return twin && { ...twin, alreadyListed: true }
}

// Nome que já está na lista: o servidor devolve o item que existia, com
// `alreadyListed`.
export const addSupply = (patientId: string, draft: SupplyDraft) =>
  createOnce(
    `supply:${patientId}:${JSON.stringify(draft)}`,
    async (id, createdAt) => {
      const body = { ...draft, id, createdAt }
      const saved = await sendOrKeep(
        {
          id,
          patientId,
          kind: 'supply',
          title: draft.title,
          payload: body,
          occurredAt: createdAt,
          createdAt,
          status: 'queued',
        },
        () => api<Supply>(path(patientId), { method: 'POST', body }),
      )
      return saved ?? listedTwin(patientId, id, draft.title)
    },
  )

export const editSupply = (
  { patientId, id, version }: Supply,
  draft: SupplyDraft,
) =>
  api<Supply>(path(patientId, id), {
    method: 'PUT',
    body: { ...draft, version },
  })

// "Eu compro" e "Chegou". Sobre um item que ainda não saiu do aparelho, o
// passo espera o envio dele.
const takeStep =
  (action: Step['action']) =>
  ({ patientId, id, title }: Supply) =>
    withIntent(`supply:${action}:${id}`, (stepId, at) =>
      sendOrKeep(
        {
          id: stepId,
          patientId,
          kind: 'supply',
          operation: 'update',
          dependsOn: id,
          title,
          payload: { id, action, at } satisfies Step,
          occurredAt: at,
          createdAt: at,
          status: 'queued',
        },
        () =>
          api<Supply>(`${path(patientId, id)}/${action}`, { method: 'POST' }),
      ),
    )

export const claimSupply = takeStep('claim')
export const completeSupply = takeStep('complete')

const NOT_SENT = 'Ainda não foi enviado. Tente de novo.'

// O passo que nunca saiu do aparelho é só tirado da fila. O que já teve um
// pedido enviado pode ter sido gravado: aí só o servidor desfaz, depois do
// envio.
async function dropUnsentStep({ patientId, id }: Supply) {
  const last = queuedOf(patientId).findLast(
    ({ operation, payload }) => operation && (payload as Step).id === id,
  )
  if (!last) return false
  let dropped = false
  await changeItems([last], (item) => {
    dropped = item?.status === 'queued' && !item.tried
    return dropped ? undefined : item
  })
  if (dropped) return true
  await flush()
  if (findItem('supply', last.id)?.status === 'queued') {
    throw new Error(isOnline() ? NOT_SENT : NEEDS_INTERNET)
  }
  return false
}

// Volta o último "Eu compro" ou "Chegou" da pessoa. O servidor aceita até 1
// minuto depois do toque.
export async function undoSupply(supply: Supply) {
  if (await dropUnsentStep(supply)) return
  await api(`${path(supply.patientId, supply.id)}/undo`, { method: 'POST' })
}

// "Não vou conseguir": o item volta a ficar sem ninguém.
export const releaseSupply = ({ patientId, id }: Supply) =>
  api<Supply>(`${path(patientId, id)}/release`, { method: 'POST' })

export const removeSupply = ({ patientId, id }: Supply) =>
  api(path(patientId, id), { method: 'DELETE' })
