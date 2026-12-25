import { getCurrentUser } from '../api/session.ts'

// O que fica guardado no aparelho é de uma conta só: outra conta começa do zero.
const NAME = 'zelar-offline'
const STORES = ['reads', 'outbox', 'meta'] as const
type Store = (typeof STORES)[number]
// A limpeza que não terminou é refeita antes de qualquer outra coisa.
const WIPE_PENDING = 'zelar-wipe-pending'

let opening: Promise<IDBDatabase> | null = null
let claim: { userId: string; done: Promise<void> } | null = null

function open() {
  opening ??= new Promise((resolve, reject) => {
    const request = indexedDB.open(NAME, 1)
    request.onupgradeneeded = () => {
      const database = request.result
      STORES.filter(
        (store) => !database.objectStoreNames.contains(store),
      ).forEach((store) => database.createObjectStore(store))
    }
    request.onsuccess = () => {
      const database = request.result
      // Outra aba, já na versão seguinte, precisa atualizar o banco.
      database.onversionchange = () => {
        database.close()
        opening = null
      }
      resolve(database)
    }
    request.onerror = () => reject(request.error)
  })
  return opening
}

async function run<T>(
  store: Store,
  mode: IDBTransactionMode,
  work: (store: IDBObjectStore) => IDBRequest<T>,
) {
  const database = await open()
  return new Promise<T>((resolve, reject) => {
    const transaction = database.transaction(store, mode)
    const request = work(transaction.objectStore(store))
    transaction.oncomplete = () => resolve(request.result)
    transaction.onabort = () => reject(transaction.error)
  })
}

export const readAll = <T>(store: Store) =>
  run<T[]>(store, 'readonly', (target) => target.getAll())

export const readOne = <T>(store: Store, key: string) =>
  run<T | undefined>(store, 'readonly', (target) => target.get(key))

export const write = (store: Store, key: string, value: unknown) =>
  run(store, 'readwrite', (target) => target.put(value, key))

export const remove = (store: Store, key: string | IDBKeyRange) =>
  run(store, 'readwrite', (target) => target.delete(key))

// Lê e regrava na mesma transação (`undefined` apaga): outra aba não entra no
// meio. Devolve o que ficou.
export async function update<T>(
  store: Store,
  key: string,
  change: (value: T | undefined) => T | undefined,
) {
  const database = await open()
  return new Promise<T | undefined>((resolve, reject) => {
    const transaction = database.transaction(store, 'readwrite')
    const target = transaction.objectStore(store)
    const request = target.get(key)
    let next: T | undefined
    request.onsuccess = () => {
      next = change(request.result)
      if (next === undefined) target.delete(key)
      else target.put(next, key)
    }
    transaction.oncomplete = () => resolve(next)
    transaction.onabort = () => reject(transaction.error)
  })
}

const clearAll = () =>
  Promise.all(
    STORES.map((store) => run(store, 'readwrite', (target) => target.clear())),
  )

async function claimFor(userId: string) {
  await finishWipe()
  if ((await readOne<string>('meta', 'owner')) === userId) return
  await clearAll()
  await write('meta', 'owner', userId)
}

// Há conta, e o que está guardado é dela? O que era de outra é apagado antes.
export async function isOwned() {
  const userId = getCurrentUser()?.id
  if (!userId) return false
  if (claim?.userId !== userId) claim = { userId, done: claimFor(userId) }
  await claim.done
  return getCurrentUser()?.id === userId
}

export async function wipe() {
  claim = null
  localStorage.setItem(WIPE_PENDING, '1')
  await clearAll()
  localStorage.removeItem(WIPE_PENDING)
}

export const finishWipe = async () => {
  if (localStorage.getItem(WIPE_PENDING)) await wipe()
}
