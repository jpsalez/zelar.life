import { useState } from 'react'
import { getTasks } from '../../api/records.ts'
import { useDayQuery } from './day/useDayQuery.ts'

// Sem paciente (cadastro ainda por fazer) não há o que buscar.
const loadTasks = async (patientId: string, date: string) =>
  patientId ? getTasks(patientId, date) : []

// Dono das tarefas de hoje, para o painel e o Assistente baterem com a tela
// Tarefas.
export function useTodayTasks(patientId: string, today: string) {
  const [version, setVersion] = useState(0)
  const { data: todayTasks } = useDayQuery(loadTasks, patientId, today, version)

  return {
    todayTasks,
    refresh: () => setVersion((current) => current + 1),
  }
}
