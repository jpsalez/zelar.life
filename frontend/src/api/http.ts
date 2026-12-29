import { recall, remember } from '../offline/reads.ts'
import { setEmailHeld } from './emailGate.ts'
import { ApiError, hasCode, NetworkError } from './errors.ts'
import {
  getAccessToken,
  getCurrentUser,
  refreshSession,
  syncUser,
} from './session.ts'
import { send } from './transport.ts'

export {
  CHANGED_MEANWHILE,
  conflictOf,
  errorMessage,
  hasCode,
} from './errors.ts'

type Options = {
  method?: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
  body?: unknown // objeto vira JSON; FormData segue como está
  deviceTime?: boolean // manda o relógio do aparelho
  signal?: AbortSignal
}

let onAccessLost = () => {}

// Quem guarda a lista de pacientes a recarrega quando um deles some.
export function setAccessLostHandler(handler: () => void) {
  onAccessLost = handler
}

function toInit({ method = 'GET', body, deviceTime, signal }: Options) {
  const headers = new Headers()
  const isForm = body instanceof FormData
  if (body !== undefined && !isForm) {
    headers.set('Content-Type', 'application/json')
  }
  if (deviceTime) headers.set('X-Device-Time', new Date().toISOString())
  const payload = isForm ? body : body && JSON.stringify(body)
  return { method, headers, signal, body: payload as BodyInit | undefined }
}

const lostPatient = (path: string, error: unknown) =>
  path.startsWith('/patients/') &&
  error instanceof ApiError &&
  (error.code === 'forbidden' || error.code === 'not_found')

function sendAuthorized(path: string, init: ReturnType<typeof toInit>) {
  init.headers.set('Authorization', `Bearer ${getAccessToken()}`)
  return send(path, init).catch((error) => {
    if (hasCode(error, 'email_unconfirmed')) setEmailHeld(true)
    if (lostPatient(path, error)) onAccessLost()
    throw error
  })
}

const isExpired = (error: unknown) =>
  error instanceof ApiError && error.status === 401

// A recusa da renovação não passa por `lostPatient`: é da sessão, não do
// paciente.
async function request(path: string, options: Options) {
  const init = toInit(options)
  if (!getAccessToken() && getCurrentUser()) await refreshSession()
  return sendAuthorized(path, init).catch(async (error) => {
    if (!isExpired(error)) throw error
    await refreshSession()
    return sendAuthorized(path, init)
  })
}

// Resposta lida aos poucos: quem chama lê o corpo e encerra pelo `signal`.
export const openStream = (path: string, signal: AbortSignal) =>
  request(path, { signal })

// Resposta pedida por uma conta e chegada depois de ela sair não é entregue.
async function forSameUser<T>(work: () => Promise<T>) {
  syncUser()
  const userId = getCurrentUser()?.id
  const result = await work()
  if (getCurrentUser()?.id !== userId) {
    throw new Error('A conta mudou. Tente de novo.')
  }
  return result
}

// A resposta em JSON; 204 vira `undefined`. Sem rede, uma leitura devolve a
// última resposta guardada no aparelho, se houver.
export const api = <T = void>(path: string, options: Options = {}) =>
  forSameUser(async () => {
    const isRead = (options.method ?? 'GET') === 'GET'
    try {
      const response = await request(path, options)
      const data = response.status === 204 ? undefined : await response.json()
      if (isRead) await remember(path, data)
      return data as T
    } catch (error) {
      const kept =
        isRead && error instanceof NetworkError && (await recall(path))
      if (!kept) throw error
      return kept.data as T
    }
  })

// O nome que o servidor deu ao arquivo (`filename*=UTF-8''...`).
function fileName(disposition: string | null) {
  const encoded = disposition?.match(/filename\*=UTF-8''([^;]+)/i)?.[1]
  return encoded && decodeURIComponent(encoded)
}

// Arquivos vão pelo mesmo cliente: o token nunca entra na URL.
export const download = (path: string) =>
  forSameUser(async () => {
    const response = await request(path, {})
    return {
      blob: await response.blob(),
      name: fileName(response.headers.get('Content-Disposition')),
    }
  })
