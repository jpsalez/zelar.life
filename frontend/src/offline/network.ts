// O navegador diz que há rede mesmo sem alcançar o servidor: vale também o que
// o último pedido mostrou.
let online = navigator.onLine
const listeners = new Set<() => void>()

export const isOnline = () => online

export function subscribeOnline(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function setOnline(next: boolean) {
  if (next === online) return
  online = next
  listeners.forEach((listener) => listener())
}

window.addEventListener('online', () => setOnline(true))
window.addEventListener('offline', () => setOnline(false))

// A volta da rede, dita pelo navegador. Quem busca ou envia de novo ouve isto,
// e não o estado acima: um pedido que falha enquanto outros passam faria o
// estado oscilar e os pedidos se repetirem sem parar.
export function onReconnect(listener: () => void) {
  window.addEventListener('online', listener)
  return () => window.removeEventListener('online', listener)
}
