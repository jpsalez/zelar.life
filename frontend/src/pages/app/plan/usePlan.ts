import { useCallback, useEffect, useState } from 'react'
import {
  type CarePlan,
  getPlan,
  getPlanHistory,
  type HistoryEntry,
} from '../../../api/plan.ts'

type PlanData = { plan: CarePlan; history: HistoryEntry[] }

// O plano do paciente (e o Histórico, para quem o vê). `reload` busca de novo
// mantendo o que está na tela; `retry` volta ao "carregando". A página remonta
// a cada paciente (ver AppLayout), então o estado nunca mistura pacientes.
export function usePlan(patientId: string, withHistory: boolean) {
  const [data, setData] = useState<PlanData | null>(null)
  const [failed, setFailed] = useState(false)
  const [attempt, setAttempt] = useState(0)

  const load = useCallback(
    () =>
      Promise.all([
        getPlan(patientId),
        withHistory ? getPlanHistory(patientId) : [],
      ]).then(([plan, history]) => ({ plan, history })),
    [patientId, withHistory],
  )

  useEffect(() => {
    let cancelled = false
    load().then(
      (loaded) => !cancelled && setData(loaded),
      () => !cancelled && setFailed(true),
    )
    return () => {
      cancelled = true
    }
  }, [load, attempt])

  return {
    data,
    failed,
    // Nunca falha: se não conseguir, a tela mostra o erro de carregar.
    reload: () => load().then(setData, () => setFailed(true)),
    retry: () => {
      setData(null)
      setFailed(false)
      setAttempt((current) => current + 1)
    },
  }
}
