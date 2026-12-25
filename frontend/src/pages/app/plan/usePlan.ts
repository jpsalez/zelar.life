import { useCallback, useEffect, useState } from 'react'
import {
  type CarePlan,
  getPlan,
  getPlanHistory,
  HISTORY_PAGE,
  type HistoryEntry,
} from '../../../api/plan.ts'
import { NetworkError } from '../../../api/errors.ts'
import { useAction } from '../../../hooks/useAction.ts'

type PlanData = { plan: CarePlan; history: HistoryEntry[]; hasMore: boolean }

// Sem internet o plano abre do que está no aparelho; o histórico não é guardado.
const emptyOffline = (error: unknown): HistoryEntry[] => {
  if (error instanceof NetworkError) return []
  throw error
}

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
        withHistory ? getPlanHistory(patientId).catch(emptyOffline) : [],
      ]).then(([plan, history]) => ({
        plan,
        history,
        hasMore: history.length === HISTORY_PAGE,
      })),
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

  const more = useAction(async () => {
    const last = data?.history.at(-1)
    if (!last) return
    const older = await getPlanHistory(patientId, last.id)
    setData(
      (current) =>
        current && {
          ...current,
          history: [...current.history, ...older],
          hasMore: older.length === HISTORY_PAGE,
        },
    )
  })

  return {
    data,
    failed,
    more,
    // Nunca falha: se não conseguir, a tela mostra o erro de carregar.
    async reload() {
      try {
        const loaded = await load()
        setData(loaded)
        return loaded
      } catch {
        setFailed(true)
        return null
      }
    },
    retry: () => {
      setData(null)
      setFailed(false)
      setAttempt((current) => current + 1)
    },
  }
}
