import { useCallback, useEffect, useState } from 'react'
import { getPendingCount } from '../../api/inbox.ts'
import { useDisconnectedRefresh } from '../../hooks/useDisconnectedRefresh.ts'
import { useServerEvent } from '../../hooks/useServerEvent.ts'

// Quantos avisos pedem resposta: a cada troca de tela e a cada
// aviso novo (sem os eventos, de minuto em minuto).
export function usePendingCount(signedIn: boolean, pathname: string) {
  const [count, setCount] = useState(0)

  // Sem resposta, fica o número que já se sabia.
  const refresh = useCallback(
    () => void getPendingCount().then(setCount, () => {}),
    [],
  )
  useEffect(() => {
    if (signedIn) refresh()
  }, [signedIn, pathname, refresh])
  useServerEvent('inbox', refresh)
  useDisconnectedRefresh(refresh)

  return { pendingCount: count, refreshPendingCount: refresh }
}
