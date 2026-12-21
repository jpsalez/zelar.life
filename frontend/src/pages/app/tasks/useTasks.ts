import { useEffect, useState } from 'react'
import { getTasks, type Task } from '../../../api/records.ts'

type Loaded = { patientId: string; date: string; tasks: Task[] }

export function useTasks(patientId: string, date: string) {
  const [loaded, setLoaded] = useState<Loaded | 'error' | null>(null)
  const [version, setVersion] = useState(0)

  useEffect(() => {
    let cancelled = false
    getTasks(patientId, date).then(
      (tasks) => !cancelled && setLoaded({ patientId, date, tasks }),
      () => !cancelled && setLoaded('error'),
    )
    return () => {
      cancelled = true
    }
  }, [patientId, date, version])

  // Ao trocar de dia mostra "carregando"; ao recarregar depois de gravar
  // mantém a lista que já está na tela.
  const tasks =
    loaded &&
    loaded !== 'error' &&
    loaded.date === date &&
    loaded.patientId === patientId
      ? loaded.tasks
      : null

  return {
    tasks,
    failed: loaded === 'error',
    reload: () => setVersion((current) => current + 1),
    retry: () => {
      setLoaded(null)
      setVersion((current) => current + 1)
    },
  }
}
