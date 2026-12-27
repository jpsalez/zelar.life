import { useCallback, useEffect, useRef, useState } from 'react'
import {
  type CarePlan,
  getPlan,
  getPlanHistory,
  HISTORY_PAGE,
  type HistoryEntry,
} from '../../../api/plan.ts'
import { NetworkError } from '../../../api/errors.ts'
import { useAction } from '../../../hooks/useAction.ts'
import { useAppContext } from '../useAppContext.ts'

type PlanData = { plan: CarePlan; history: HistoryEntry[]; hasMore: boolean }

// Sem internet o plano abre do que está no aparelho; o histórico não é guardado.
const emptyOffline = (error: unknown): HistoryEntry[] => {
  if (error instanceof NetworkError) return []
  throw error
}

// A busca traz só a primeira página: o que já tinha sido aberto fica embaixo.
function keepOpened(loaded: PlanData, current: PlanData | null): PlanData {
  if (!current) return loaded
  // Sem rede o histórico não vem.
  if (loaded.history.length === 0) {
    return { ...loaded, history: current.history, hasMore: current.hasMore }
  }
  const last = loaded.history.at(-1)?.id
  const at = current.history.findIndex(({ id }) => id === last)
  const older = at < 0 ? [] : current.history.slice(at + 1)
  if (older.length === 0) return loaded
  return {
    ...loaded,
    history: [...loaded.history, ...older],
    hasMore: current.hasMore,
  }
}

// O plano do paciente (e o Histórico, para quem o vê). `reload` busca de novo
// mantendo o que está na tela; `retry` volta ao "carregando". A página remonta
// a cada paciente (ver AppLayout), então o estado nunca mistura pacientes.
export function usePlan(patientId: string, withHistory: boolean) {
  const [data, setData] = useState<PlanData | null>(null)
  const [failed, setFailed] = useState(false)
  const [attempt, setAttempt] = useState(0)
  const { revision } = useAppContext()
  const shown = useRef(false)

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
      (loaded) => {
        if (cancelled) return
        shown.current = true
        setData((current) => keepOpened(loaded, current))
      },
      // Se só a busca em silêncio falhar, fica o que já estava na tela.
      () => !cancelled && !shown.current && setFailed(true),
    )
    return () => {
      cancelled = true
    }
  }, [load, attempt, revision])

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
        setData((current) => keepOpened(loaded, current))
        return loaded
      } catch {
        setFailed(true)
        return null
      }
    },
    retry: () => {
      shown.current = false
      setData(null)
      setFailed(false)
      setAttempt((current) => current + 1)
    },
  }
}
