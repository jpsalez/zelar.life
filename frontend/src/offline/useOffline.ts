import { useEffect, useEffectEvent, useSyncExternalStore } from 'react'
import { isOnline, onReconnect, subscribeOnline } from './network.ts'
import { getOutbox, subscribeOutbox } from './outbox.ts'

export const useOnline = () => useSyncExternalStore(subscribeOnline, isOnline)

export const useOutbox = () => useSyncExternalStore(subscribeOutbox, getOutbox)

export function useReconnect(onBack: () => void) {
  const back = useEffectEvent(onBack)
  useEffect(() => onReconnect(back), [])
}

// Avisa quando a fila muda (algo entrou, saiu ou foi recusado) e quando a
// conexão volta: o que está na tela pode ter mudado.
export function useSyncChange(onChange: () => void) {
  const changed = useEffectEvent(onChange)
  useReconnect(onChange)

  useEffect(() => {
    let seen = getOutbox().items
    return subscribeOutbox(() => {
      if (getOutbox().items === seen) return
      seen = getOutbox().items
      changed()
    })
  }, [])
}
