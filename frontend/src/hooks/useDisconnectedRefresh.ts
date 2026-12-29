import { useEffect, useEffectEvent, useSyncExternalStore } from 'react'
import { isConnected, subscribeConnection } from '../api/events.ts'

const REFRESH_MS = 60_000

// Sem os eventos do servidor, ou se a busca falhou, pergunta de minuto em minuto. Na aba
// oculta não: ao voltar, a reconexão busca tudo.
export function useDisconnectedRefresh(refresh: () => void, failed = false) {
  const connected = useSyncExternalStore(subscribeConnection, isConnected)
  const tick = useEffectEvent(refresh)
  useEffect(() => {
    if (connected && !failed) return
    const timer = setInterval(() => {
      if (!document.hidden) tick()
    }, REFRESH_MS)
    return () => clearInterval(timer)
  }, [connected, failed])
}
