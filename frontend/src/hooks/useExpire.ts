import { useEffect, useEffectEvent } from 'react'

const DEFAULT_DURATION_MS = 8000

// O tempo que se tem para desfazer. A contagem começa quando o aviso aparece.
export function useExpire(
  onExpire: () => void,
  duration = DEFAULT_DURATION_MS, // em milissegundos
) {
  const expire = useEffectEvent(onExpire)

  useEffect(() => {
    const timer = setTimeout(expire, duration)
    return () => clearTimeout(timer)
  }, [duration])
}
