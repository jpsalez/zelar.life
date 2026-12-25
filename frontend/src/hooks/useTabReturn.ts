import { useEffect, useEffectEvent } from 'react'

// Chama quando a pessoa volta para a aba: o que está na tela pode ter mudado.
export function useTabReturn(onReturn: () => void) {
  const returned = useEffectEvent(onReturn)

  useEffect(() => {
    const check = () => {
      if (!document.hidden) returned()
    }
    document.addEventListener('visibilitychange', check)
    return () => document.removeEventListener('visibilitychange', check)
  }, [])
}
