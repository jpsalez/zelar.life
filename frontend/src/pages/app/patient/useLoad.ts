import { useEffect, useState } from 'react'

// Carrega o que a aba mostra. `reload` mantém o que está na tela; `load` precisa
// ser estável (useCallback).
export function useLoad<T>(load: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null)
  const [failed, setFailed] = useState(false)
  const [version, setVersion] = useState(0)

  useEffect(() => {
    let cancelled = false
    load().then(
      (loaded) => !cancelled && setData(loaded),
      () => !cancelled && setFailed(true),
    )
    return () => {
      cancelled = true
    }
  }, [load, version])

  const reload = () => {
    setFailed(false)
    setVersion((current) => current + 1)
  }

  return { data, failed, reload }
}
