import { useState } from 'react'
import { getTasks } from '../../api/records.ts'
import { useDayQuery } from './day/useDayQuery.ts'

// Dono das tarefas de hoje, para o painel e o Assistente baterem com a tela
// Tarefas.
export function useTodayTasks(patientId: string, today: string) {
  const [version, setVersion] = useState(0)
  const { data: todayTasks } = useDayQuery(getTasks, patientId, today, version)

  return {
    todayTasks,
    refresh: () => setVersion((current) => current + 1),
  }
}
