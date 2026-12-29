import { useSyncExternalStore } from 'react'
import { getDeviceKey, registerDevice, removeDevice } from '../api/devices.ts'
import { getCurrentUser } from '../api/session.ts'
import { nativeApp } from '../utils/nativeApp.ts'

// As notificações com o app fechado (Web Push) neste aparelho.
export type PushState =
  | 'hidden' // sem chave no servidor, sem conta ou sem suporte
  | 'install' // iPhone: só com o app na tela de início
  | 'denied' // bloqueado no navegador
  | 'ask' // falta a permissão
  | 'off' // com permissão e sem inscrição
  | 'on'

// A pessoa desligou neste aparelho: abrir o app não inscreve de novo.
const TURNED_OFF = 'zelar-push-off'

let state: PushState = 'hidden'
const listeners = new Set<() => void>()

function set(next: PushState) {
  state = next
  listeners.forEach((listener) => listener())
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export const usePushState = () => useSyncExternalStore(subscribe, () => state)

export const isIOS = () =>
  /iPad|iPhone|iPod/.test(navigator.userAgent) ||
  // O iPad se apresenta como Mac.
  (navigator.userAgent.includes('Macintosh') && navigator.maxTouchPoints > 1)

export const isInstalled = () =>
  nativeApp !== undefined ||
  matchMedia('(display-mode: standalone)').matches ||
  ('standalone' in navigator && navigator.standalone === true)

const isSupported = () =>
  'serviceWorker' in navigator &&
  'PushManager' in window &&
  'Notification' in window

const base64url = (bytes: ArrayBuffer | Uint8Array) =>
  btoa(String.fromCharCode(...new Uint8Array(bytes)))
    .replaceAll('+', '-')
    .replaceAll('/', '_')
    .replaceAll('=', '')

// O que o servidor precisa para enviar, num texto só.
function tokenOf(subscription: PushSubscription) {
  const { endpoint, keys } = subscription.toJSON()
  const json = JSON.stringify({ endpoint, ...keys })
  return base64url(new TextEncoder().encode(json))
}

async function currentSubscription() {
  const registration = await navigator.serviceWorker?.getRegistration()
  return registration?.pushManager?.getSubscription()
}

// Tira do aparelho e do servidor. Sem internet, a inscrição morre aqui e o
// servidor a descarta quando o envio for recusado.
export async function leavePush() {
  const subscription = await currentSubscription()
  if (!subscription) return
  const token = tokenOf(subscription)
  await subscription.unsubscribe()
  await removeDevice(token).catch(() => {})
}

async function register(publicKey: string) {
  const { pushManager } = await navigator.serviceWorker.ready
  let subscription = await pushManager.getSubscription()
  const key = subscription?.options.applicationServerKey
  // O servidor trocou de chave: a inscrição antiga não serve mais.
  if (key && base64url(key) !== publicKey) {
    await leavePush()
    subscription = null
  }
  subscription ??= await pushManager.subscribe({
    userVisibleOnly: true,
    applicationServerKey: publicKey,
  })
  await registerDevice(tokenOf(subscription))
}

async function sync() {
  if (!getCurrentUser()) {
    await (await currentSubscription())?.unsubscribe()
    return set('hidden')
  }
  const { publicKey } = await getDeviceKey()
  if (!publicKey) return set('hidden')
  if (isIOS() && !isInstalled()) return set('install')
  if (!isSupported()) return set('hidden')
  if (Notification.permission === 'denied') return set('denied')
  if (Notification.permission === 'default') return set('ask')
  if (localStorage.getItem(TURNED_OFF)) return set('off')
  await register(publicKey).catch((error) => {
    set('off')
    throw error
  })
  set('on')
}

let turn: Promise<unknown> = Promise.resolve()

// Ao abrir o app e ao trocar de conta: confere e renova, um de cada vez.
export function syncPush() {
  const done = turn.then(sync)
  turn = done.catch(() => {})
  return done
}

// Só num toque: é quando o navegador deixa pedir a permissão.
export async function enablePush() {
  await Notification.requestPermission()
  localStorage.removeItem(TURNED_OFF)
  await syncPush().catch(() => {
    throw new Error('Não deu para ativar os avisos. Tente de novo.')
  })
}

export async function disablePush() {
  localStorage.setItem(TURNED_OFF, '1')
  await leavePush()
  set('off')
}
