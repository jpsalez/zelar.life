import { useCallback, useEffect, useRef, useState } from 'react'
import { getSchedule, type Schedule } from '../../../api/schedule.ts'

// `schedule` nulo é a busca que falhou.
type Loaded = { key: string; schedule: Schedule | null }

// Busca a escala de um período. Ao trocar de período ou de paciente mostra
// "carregando"; ao recarregar depois de gravar mantém o que já está na tela.
export function useSchedule(patientId: string, from: string, to: string) {
  const [loaded, setLoaded] = useState<Loaded | null>(null)
  const key = `${patientId}|${from}|${to}`
  const currentKey = useRef(key)

  const fetchSchedule = useCallback(
    () =>
      getSchedule(patientId, from, to).then(
        (schedule): Loaded => ({ key, schedule }),
        (): Loaded => ({ key, schedule: null }),
      ),
    [patientId, from, to, key],
  )

  useEffect(() => {
    currentKey.current = key
    let ignore = false
    fetchSchedule().then((result) => !ignore && setLoaded(result))
    return () => {
      ignore = true
    }
  }, [key, fetchSchedule])

  // Uma resposta de outro período, que chegou atrasada, não entra; se a busca
  // falhar, fica o que já estava na tela.
  const reload = useCallback(
    () =>
      fetchSchedule().then((result) => {
        if (currentKey.current === result.key) {
          setLoaded((previous) =>
            !result.schedule &&
            previous?.key === result.key &&
            previous.schedule
              ? previous
              : result,
          )
        }
        return result.schedule
      }),
    [fetchSchedule],
  )

  const current = loaded?.key === key ? loaded : null
  return {
    schedule: current?.schedule ?? null,
    failed: current !== null && current.schedule === null,
    reload,
    retry() {
      setLoaded(null)
      return reload()
    },
  }
}
