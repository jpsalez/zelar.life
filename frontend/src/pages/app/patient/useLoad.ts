import { useEffect, useRef, useState } from 'react'
import { useOutletContext } from 'react-router'
import type { AppContext } from '../useAppContext.ts'

// Carrega o que a aba mostra, e busca de novo quando algo foi gravado. `reload`
// mantém o que está na tela e termina com o dado novo já guardado; `load`
// precisa ser estável (useCallback).
export function useLoad<T>(load: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null)
  const [failed, setFailed] = useState(false)
  // Há quem use fora da tela do paciente, onde não há o que acompanhar.
  const revision = useOutletContext<AppContext | undefined>()?.revision
  const shown = useRef<typeof load>(null)

  useEffect(() => {
    let cancelled = false
    load().then(
      (loaded) => {
        if (cancelled) return
        shown.current = load
        setData(loaded)
        setFailed(false)
      },
      // Se só a busca em silêncio falhar, fica o que já estava na tela.
      () => !cancelled && shown.current !== load && setFailed(true),
    )
    return () => {
      cancelled = true
    }
  }, [load, revision])

  const reload = () => {
    setFailed(false)
    return load().then(setData, () => setFailed(true))
  }

  return { data, setData, failed, reload }
}
