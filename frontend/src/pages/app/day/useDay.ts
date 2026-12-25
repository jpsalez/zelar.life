import { useOutletContext } from 'react-router'
import type { Patient } from '../../../api/care.ts'
import type { ExtraRecord, Task } from '../../../api/records.ts'

// O que o DayLayout entrega às telas do dia (Tarefas).
export type DayContext = {
  patient: Patient
  today: string
  date: string
  setDate: (date: string) => void
  // Muda a cada registro gravado, para as telas buscarem de novo.
  revision: number
  recording: {
    canRecord: boolean // só o dia de hoje
    error: string
    open: (task: Task) => void
    openRecord: (extra: ExtraRecord) => void
    skip: (task: Task) => void
    check: (task: Task) => void
    chooseType: () => void
  }
}

export function useDay() {
  return useOutletContext<DayContext>()
}
