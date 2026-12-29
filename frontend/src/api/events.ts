import { onReconnect } from '../offline/network.ts'
import { openStream } from './http.ts'
import { getCurrentUser, subscribeSession } from './session.ts'

export type Topic = 'emergency' | 'inbox' | 'care'
type ServerEvent = { patientId: string; topic: Topic }
type Subscriber = { topic: Topic; patientId?: string; notify: () => void }

const SILENCE_MS = 25_000 // o servidor manda um comentário a cada 10 s
const GATHER_MS = 300 // uma rajada de eventos vira uma busca só
const STABLE_MS = 5000 // fluxo que dura menos que isso conta como falha
const RETRY_MS = 1000
const MAX_RETRY_MS = 30_000

const subscribers = new Set<Subscriber>()
const connectionListeners = new Set<() => void>()
let connected = false
let openFor: string | undefined // a conta da conexão aberta ou por abrir
let current: AbortController | null = null
let retry: ReturnType<typeof setTimeout>
let failures = 0

export const isConnected = () => connected

export function subscribeConnection(listener: () => void) {
  connectionListeners.add(listener)
  return () => {
    connectionListeners.delete(listener)
  }
}

function setConnected(next: boolean) {
  if (next === connected) return
  connected = next
  connectionListeners.forEach((listener) => listener())
}

// `listener` é chamado quando o assunto muda no servidor (sem `patientId`, de
// qualquer paciente) e a cada (re)conexão, porque eventos podem ter se perdido.
export function subscribeEvents(
  topic: Topic,
  listener: () => void,
  patientId?: string,
) {
  let gathering: ReturnType<typeof setTimeout> | undefined
  const notify = () => {
    gathering ??= setTimeout(() => {
      gathering = undefined
      listener()
    }, GATHER_MS)
  }
  const subscriber = { topic, patientId, notify }
  subscribers.add(subscriber)
  queueMicrotask(sync)
  return () => {
    clearTimeout(gathering)
    subscribers.delete(subscriber)
    // Adiado: quem sai para assinar de novo em seguida não derruba a conexão.
    queueMicrotask(sync)
  }
}

function dispatch({ topic, patientId }: ServerEvent) {
  for (const subscriber of subscribers) {
    if (subscriber.topic !== topic) continue
    if (subscriber.patientId && subscriber.patientId !== patientId) continue
    subscriber.notify()
  }
}

// Há conexão enquanto há quem ouça, sessão e a aba à vista.
function sync() {
  const wanted =
    subscribers.size > 0 && !document.hidden ? getCurrentUser()?.id : undefined
  if (wanted === openFor) return
  openFor = wanted
  close()
  if (wanted) void connect()
}

function close() {
  clearTimeout(retry)
  failures = 0
  const open = current
  current = null
  open?.abort()
  setConnected(false)
}

async function connect() {
  const own = new AbortController()
  current = own
  let silence = setTimeout(() => own.abort(), SILENCE_MS)
  let connectedAt: number | undefined
  let ended = false
  try {
    const response = await openStream('/events', own.signal)
    const type = response.headers.get('Content-Type')
    // Uma página ou um JSON com 200 não pode passar por conexão de pé.
    if (!type?.startsWith('text/event-stream') || !response.body) {
      throw new Error('Sem fluxo de eventos.')
    }
    const reader = response.body.getReader()
    const decoder = new TextDecoder()
    let pending = ''
    while (true) {
      const { done, value } = await reader.read()
      if (done) break
      clearTimeout(silence)
      silence = setTimeout(() => own.abort(), SILENCE_MS)
      // Só vale como conectado quando chega algo: um intermediário pode segurar
      // o fluxo depois dos cabeçalhos.
      if (connectedAt === undefined) {
        connectedAt = Date.now()
        setConnected(true)
        for (const subscriber of subscribers) subscriber.notify()
      }
      const lines = (pending + decoder.decode(value, { stream: true })).split(
        '\n',
      )
      pending = lines.pop() ?? ''
      for (const line of lines) {
        if (line.startsWith('data:')) dispatch(JSON.parse(line.slice(5)))
      }
    }
    ended = true
  } catch {
    // Rede, recusa ou silêncio: tenta de novo.
  }
  clearTimeout(silence)
  own.abort()
  if (current !== own) return // fechada de propósito
  current = null
  setConnected(false)
  retry = setTimeout(connect, retryDelay(connectedAt, ended))
}

// Encerrar um fluxo que vinha bem é normal (o acesso vence): volta logo. Na
// falha, a espera dobra. O sorteio evita que os aparelhos voltem juntos.
function retryDelay(connectedAt: number | undefined, ended: boolean) {
  const stable =
    connectedAt !== undefined && Date.now() - connectedAt >= STABLE_MS
  if (stable) failures = 0
  if (stable && ended) return Math.random() * RETRY_MS
  failures += 1
  const limit = Math.min(MAX_RETRY_MS, RETRY_MS * 2 ** failures)
  return limit * (0.5 + Math.random() / 2)
}

subscribeSession(sync)
document.addEventListener('visibilitychange', sync)
window.addEventListener('offline', () => current?.abort())
onReconnect(() => {
  if (!openFor) return
  close()
  void connect()
})
