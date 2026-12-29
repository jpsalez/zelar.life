import { useEffect, useEffectEvent } from 'react'
import type { Task } from '../../../api/records.ts'
import { msToNextChange } from './day.ts'

// Busca de novo na hora em que o relógio muda alguma tarefa.
export function useTaskClock(tasks: Task[] | null, refresh: () => void) {
  const tick = useEffectEvent(refresh)
  useEffect(() => {
    const delay = tasks && msToNextChange(tasks)
    if (!delay) return
    const timer = setTimeout(() => tick(), delay)
    return () => clearTimeout(timer)
  }, [tasks])
}
