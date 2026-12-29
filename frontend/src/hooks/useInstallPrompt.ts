import { useSyncExternalStore } from 'react'

// O Chrome oferece a instalação uma vez, logo ao abrir: o pedido é guardado
// aqui até a pessoa tocar no botão da apresentação.
type InstallPrompt = Event & { prompt: () => Promise<unknown> }

let offered: InstallPrompt | null = null
const listeners = new Set<() => void>()

function set(next: InstallPrompt | null) {
  offered = next
  listeners.forEach((listener) => listener())
}

window.addEventListener('beforeinstallprompt', (event) => {
  if (!['/', '/apresentacao'].includes(location.pathname)) return
  event.preventDefault()
  set(event as InstallPrompt)
})

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

// Abre a instalação do navegador. Sem oferta, devolve `null`. Cada oferta só
// vale uma vez.
export function useInstallPrompt() {
  const prompt = useSyncExternalStore(subscribe, () => offered)
  return (
    prompt &&
    (() => {
      set(null)
      void prompt.prompt()
    })
  )
}
