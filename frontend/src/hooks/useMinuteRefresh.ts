import { useEffect, useEffectEvent } from 'react'

const REFRESH_MS = 60_000

// Com a tela aberta, busca de novo: o relógio anda e outra pessoa grava.
export function useMinuteRefresh(refresh: () => void) {
  const tick = useEffectEvent(refresh)
  useEffect(() => {
    const timer = setInterval(() => tick(), REFRESH_MS)
    return () => clearInterval(timer)
  }, [])
}
