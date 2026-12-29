import { getCurrentUser } from '../api/session.ts'
import { onReconnect } from './network.ts'

// A versão nova do app fica à espera até a pessoa aceitar (spec 15); fechando
// todas as abas, ela entra sozinha na próxima abertura. Sem conta, na apresentação
// e no login, não há onde aceitar nem trabalho a perder: ela entra na hora.
const OUTSIDE = ['/', '/apresentacao', '/entrar']
let waiting: ServiceWorker | null = null
const listeners = new Set<() => void>()

export const hasUpdate = () => waiting !== null

export function subscribeUpdate(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export const applyUpdate = () => waiting?.postMessage('activate')

function watch(registration: ServiceWorkerRegistration) {
  const offer = () => {
    // Na primeira instalação não há versão anterior a trocar.
    if (!registration.waiting || !navigator.serviceWorker.controller) return
    waiting = registration.waiting
    listeners.forEach((listener) => listener())
    if (!getCurrentUser() && OUTSIDE.includes(location.pathname)) applyUpdate()
  }
  offer()
  registration.addEventListener('updatefound', () =>
    registration.installing?.addEventListener('statechange', offer),
  )
  const check = () => registration.update().catch(() => {})
  document.addEventListener('visibilitychange', () => {
    if (!document.hidden) check()
  })
  onReconnect(check)
}

// Só no build: em desenvolvimento o cache esconderia o que acabou de mudar.
export function registerServiceWorker() {
  if (!import.meta.env.PROD || !('serviceWorker' in navigator)) return
  let controlled = navigator.serviceWorker.controller !== null
  // Sem rede o registro falha, mas o que já estava instalado segue valendo.
  navigator.serviceWorker.register('/sw.js').catch(() => {})
  navigator.serviceWorker.ready.then(watch)
  // A versão nova assumiu, por esta aba ou por outra: a página recarrega nela.
  // A primeira troca, numa aba que abriu sem service worker, é só ele chegando.
  navigator.serviceWorker.addEventListener('controllerchange', () => {
    if (controlled) location.reload()
    controlled = true
  })
}
