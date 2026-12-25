import { useEffect, useState } from 'react'

// Carrega o que a aba mostra. `reload` mantém o que está na tela e termina com o
// dado novo já guardado; `load` precisa ser estável (useCallback).
export function useLoad<T>(load: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    let cancelled = false
    load().then(
      (loaded) => !cancelled && setData(loaded),
      () => !cancelled && setFailed(true),
    )
    return () => {
      cancelled = true
    }
  }, [load])

  const reload = () => {
    setFailed(false)
    return load().then(setData, () => setFailed(true))
  }

  return { data, setData, failed, reload }
}
