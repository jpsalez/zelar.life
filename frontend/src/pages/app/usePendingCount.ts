import { useCallback, useEffect, useState } from 'react'
import { getPendingCount } from '../../api/inbox.ts'

const REFRESH_MS = 60_000

// Quantos avisos pedem resposta: a cada troca de tela e de minuto em minuto.
export function usePendingCount(signedIn: boolean, pathname: string) {
  const [count, setCount] = useState(0)

  // Sem resposta, fica o número que já se sabia.
  const refresh = useCallback(
    () => void getPendingCount().then(setCount, () => {}),
    [],
  )
  useEffect(() => {
    if (!signedIn) return
    refresh()
    const timer = setInterval(refresh, REFRESH_MS)
    return () => clearInterval(timer)
  }, [signedIn, pathname, refresh])

  return { pendingCount: count, refreshPendingCount: refresh }
}
