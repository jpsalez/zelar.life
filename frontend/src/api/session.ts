import { ApiError } from './errors.ts'
import { inTurn } from './lock.ts'
import { jsonInit, send } from './transport.ts'

export type User = {
  id: string
  name: string
  email: string
  phone: string
  emailConfirmed: boolean
}

// O que entrar e renovar devolvem. O token de renovação não vem: fica num
// cookie que a página não lê.
export type Session = {
  accessToken: string
  user: User
}

type Challenge = { challenge: string }

// O token de acesso fica só na memória. No navegador fica só quem é a pessoa,
// para o app abrir sem rede.
const USER_KEY = 'zelar-user'
const SESSION_TURN = 'zelar-session-turn'
const SIGN_OUT_PENDING = 'zelar-sign-out-pending'
const SIGN_OUT_TIMEOUT_MS = 5000
const listeners = new Set<() => void>()
const userListeners = new Set<() => void>()

// Até 12/2026 a sessão ficava aqui, com o token de renovação: quem a tinha
// entra de novo.
localStorage.removeItem('zelar-session')

let accessToken = ''
let refreshing: Promise<void> | null = null
let cachedRaw: string | null = null
let cachedUser: User | null = null

// Devolve o mesmo objeto enquanto nada mudar, para servir de "snapshot".
export function getCurrentUser() {
  const raw = localStorage.getItem(USER_KEY)
  if (raw !== cachedRaw) {
    cachedRaw = raw
    cachedUser = parseUser(raw)
  }
  return cachedUser
}

function parseUser(raw: string | null): User | null {
  try {
    const user = JSON.parse(raw ?? 'null')
    return user?.id ? user : null
  } catch {
    return null
  }
}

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

export function saveSession({ accessToken: access, user }: Session) {
  localStorage.setItem(USER_KEY, JSON.stringify(user))
  localStorage.removeItem(SIGN_OUT_PENDING)
  syncUser()
  accessToken = access
  notify()
}

export function clearSession() {
  accessToken = ''
  localStorage.removeItem(USER_KEY)
  syncUser()
  notify()
}

// Entrar, renovar e sair mexem no mesmo cookie, dividido entre as abas: um por
// vez. Usar de novo um token já trocado derruba a sessão, e a resposta atrasada
// de uma saída apagaria o cookie de quem entrou em seguida.
const inSessionTurn = <T>(run: () => Promise<T>) => inTurn(SESSION_TURN, run)

// Entrar e cadastrar. Devolve o pedido do segundo passo quando a senha está
// certa e a conta ainda deve o código (202): aí nenhuma sessão foi aberta.
export const openSession = (path: string, body: unknown) =>
  inSessionTurn(async () => {
    const response = await send(path, jsonInit('POST', body))
    const answer = await response.json()
    if (response.status === 202) return (answer as Challenge).challenge
    saveSession(answer)
    return null
  })

// Ativar e desativar o segundo fator derrubam as sessões e devolvem uma nova:
// a troca do cookie passa na vez, como entrar. Dentro da vez não cabe renovar;
// com o acesso vencido, renova fora dela e repete.
export async function restartSession<T>(
  path: string,
  body: unknown,
  sessionOf: (answer: T) => Session,
) {
  const attempt = () =>
    inSessionTurn(async () => {
      const init = jsonInit('POST', body)
      init.headers = { ...init.headers, Authorization: `Bearer ${accessToken}` }
      const answer: T = await (await send(path, init)).json()
      saveSession(sessionOf(answer))
      return answer
    })
  if (!accessToken) await refreshSession()
  return attempt().catch(async (error) => {
    if (!(error instanceof ApiError && error.status === 401)) throw error
    await refreshSession()
    return attempt()
  })
}

export function refreshSession() {
  refreshing ??= inSessionTurn(renew).finally(() => {
    refreshing = null
  })
  return refreshing
}

async function renew() {
  const userId = getCurrentUser()?.id
  if (!userId) return
  try {
    const response = await send('/auth/refresh', { method: 'POST' })
    const session: Session = await response.json()
    // Outra aba saiu ou trocou de conta enquanto isso: esta resposta já não vale.
    if (getCurrentUser()?.id !== userId) return
    // O cookie era de outra conta (duas abas trocaram de conta juntas).
    if (session.user.id !== userId) return clearSession()
    saveSession(session)
  } catch (error) {
    // Só a recusa encerra (403: o servidor não aceitou a origem do pedido, e
    // repetir não muda): rede, 408, 429 e falha do servidor mantêm a sessão.
    const refused =
      error instanceof ApiError && [401, 403].includes(error.status)
    if (refused && getCurrentUser()?.id === userId) clearSession()
    throw error
  }
}

// O cookie só o servidor apaga. Sem alcançá-lo, a saída fica marcada e é
// refeita depois (`finishSignOut`); até lá, sem a pessoa guardada, ninguém
// renova.
export function revokeSession() {
  localStorage.setItem(SIGN_OUT_PENDING, '1')
  return finishSignOut()
}

// A marca é conferida já na vez: outra aba pode ter concluído a saída, ou
// alguém pode ter entrado, e aí o cookie é de quem entrou. O pedido que estoura
// o tempo é abortado antes de a vez passar.
export const finishSignOut = () =>
  inSessionTurn(async () => {
    if (!localStorage.getItem(SIGN_OUT_PENDING)) return
    try {
      await send('/auth/sign-out', {
        method: 'POST',
        signal: AbortSignal.timeout(SIGN_OUT_TIMEOUT_MS),
      })
      localStorage.removeItem(SIGN_OUT_PENDING)
    } catch {
      // Sem alcançar o servidor, o aparelho sai assim mesmo.
    }
  })
