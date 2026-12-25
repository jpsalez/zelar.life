import { ApiError } from './errors.ts'
import { jsonInit, send } from './transport.ts'

export type User = {
  id: string
  name: string
  email: string
  phone: string
  emailConfirmed: boolean
}

export type Session = {
  accessToken: string
  refreshToken: string
  user: User
}

type StoredSession = Pick<Session, 'refreshToken' | 'user'>

// O token de acesso fica só na memória; o de renovação, no navegador.
const SESSION_KEY = 'zelar-session'
const LOCK_KEY = 'zelar-session-lock'
const LOCK_TTL_MS = 10_000
const LOCK_CHECK_MS = 100
const listeners = new Set<() => void>()
const userListeners = new Set<() => void>()

let accessToken = ''
let refreshing: Promise<void> | null = null
let cachedRaw: string | null = null
let cachedSession: StoredSession | null = null

// Devolve o mesmo objeto enquanto nada mudar, para servir de "snapshot".
function readSession() {
  const raw = localStorage.getItem(SESSION_KEY)
  if (raw !== cachedRaw) {
    cachedRaw = raw
    cachedSession = parseSession(raw)
  }
  return cachedSession
}

function parseSession(raw: string | null): StoredSession | null {
  try {
    const session = JSON.parse(raw ?? 'null')
    return session?.refreshToken ? session : null
  } catch {
    return null
  }
}

export const getCurrentUser = () => readSession()?.user ?? null

let userId = getCurrentUser()?.id ?? null

export function onUserChange(listener: () => void) {
  userListeners.add(listener)
}

// Outra conta entrou, ou a sessão saiu (inclusive por outra aba): nada do
// anterior fica na memória.
export function syncUser() {
  const next = getCurrentUser()?.id ?? null
  if (next === userId) return
  userId = next
  accessToken = ''
  refreshing = null
  userListeners.forEach((listener) => listener())
}

// Antes das telas ouvirem, para já encontrarem a memória limpa.
window.addEventListener('storage', syncUser)

const notify = () => listeners.forEach((listener) => listener())

export function subscribeSession(listener: () => void) {
  listeners.add(listener)
  window.addEventListener('storage', listener)
  return () => {
    listeners.delete(listener)
    window.removeEventListener('storage', listener)
  }
}

export const getAccessToken = () => accessToken
export const getRefreshToken = () => readSession()?.refreshToken

export function saveSession({ accessToken: access, ...stored }: Session) {
  localStorage.setItem(SESSION_KEY, JSON.stringify(stored))
  syncUser()
  accessToken = access
  notify()
}

export function clearSession() {
  accessToken = ''
  localStorage.removeItem(SESSION_KEY)
  syncUser()
  notify()
}

const wait = (ms: number) => new Promise((done) => setTimeout(done, ms))

const isHeld = () =>
  Date.now() - Number(localStorage.getItem(LOCK_KEY)?.split(':')[1] ?? 0) <
  LOCK_TTL_MS

// Sem `navigator.locks` (HTTP pelo IP da rede): a vez é marcada no navegador e
// conferida logo depois, para o caso de duas abas marcarem juntas.
async function withStoredLock(run: () => Promise<void>) {
  const owner = String(Math.random())
  do {
    while (isHeld()) await wait(LOCK_CHECK_MS)
    localStorage.setItem(LOCK_KEY, `${owner}:${Date.now()}`)
    await wait(LOCK_CHECK_MS)
  } while (!localStorage.getItem(LOCK_KEY)?.startsWith(owner))
  const release = () => localStorage.removeItem(LOCK_KEY)
  // Fechar ou recarregar no meio não pode deixar a vez presa.
  window.addEventListener('pagehide', release)
  try {
    await run()
  } finally {
    window.removeEventListener('pagehide', release)
    release()
  }
}

// Usar de novo um token já trocado derruba a sessão: uma renovação por vez,
// inclusive entre abas.
export function refreshSession() {
  const inTurn = navigator.locks
    ? () => navigator.locks.request(SESSION_KEY, () => renew())
    : () => withStoredLock(() => renew())
  refreshing ??= inTurn().finally(() => {
    refreshing = null
  })
  return refreshing
}

async function renew(retried = false): Promise<void> {
  const refreshToken = getRefreshToken()
  if (!refreshToken) return
  try {
    const response = await send(
      '/auth/refresh',
      jsonInit('POST', { refreshToken }),
    )
    const session = await response.json()
    // Outra aba entrou ou saiu enquanto isso: esta resposta já não vale.
    if (getRefreshToken() === refreshToken) saveSession(session)
  } catch (error) {
    // Só a recusa encerra: rede, 408, 429 e falha do servidor mantêm a sessão.
    if (!(error instanceof ApiError && error.status === 401)) throw error
    // Outra aba pode ter trocado o token: tenta uma vez com o que está guardado.
    if (!retried && getRefreshToken() !== refreshToken) return renew(true)
    if (getRefreshToken() === refreshToken) clearSession()
    throw error
  }
}
