import { useEffect, useState } from 'react'

type Loaded<T> = { patientId: string; date: string; data: T }

// Busca os dados de um paciente num dia. `revision` muda quando algo foi
// gravado, para buscar de novo. `load` precisa ser estável (função de módulo).
export function useDayQuery<T>(
  load: (patientId: string, date: string) => Promise<T>,
  patientId: string,
  date: string,
  revision: number,
) {
  const [loaded, setLoaded] = useState<Loaded<T> | 'error' | null>(null)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    let cancelled = false
    load(patientId, date).then(
      (data) => !cancelled && setLoaded({ patientId, date, data }),
      () => !cancelled && setLoaded('error'),
    )
    return () => {
      cancelled = true
    }
  }, [load, patientId, date, revision, attempt])

  // Ao trocar de dia ou de paciente mostra "carregando"; ao recarregar depois
  // de gravar mantém o que já está na tela.
  const data =
    loaded &&
    loaded !== 'error' &&
    loaded.patientId === patientId &&
    loaded.date === date
      ? loaded.data
      : null

  return {
    data,
    failed: loaded === 'error',
    retry: () => {
      setLoaded(null)
      setAttempt((current) => current + 1)
    },
  }
}
