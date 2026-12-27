import type { Task } from '../../../api/records.ts'
import { clockNow, toMinutes } from '../../../utils/date.ts'
import { isOpen } from '../records/recordData.ts'

const SOON_MINUTES = 15 // o que está para começar já conta como "agora"

const isDue = ({ time }: Task) =>
  time !== undefined && toMinutes(time) <= toMinutes(clockNow()) + SOON_MINUTES

// O dia de hoje em partes. `doneSlot`: o horário que acabou de ser feito e
// segue no cartão "Agora" enquanto dá para desfazer.
export function splitDay(tasks: Task[], doneSlot?: string) {
  const late = tasks.filter(({ status }) => status === 'late')
  const pending = tasks.filter(({ status }) => status === 'pending')
  const slot = doneSlot ?? pending.find(isDue)?.time
  const now = tasks.filter(
    ({ time, status }) => slot && time === slot && status !== 'late',
  )
  const next = pending.filter((task) => !now.includes(task))
  const finished = tasks.filter((task) => !isOpen(task) && !now.includes(task))
  return { slot, late, now, next, finished }
}

const PERIODS = ['Manhã', 'Tarde', 'Noite']

const periodOf = ({ time = '' }: Task) =>
  time < '12:00' ? 'Manhã' : time < '18:00' ? 'Tarde' : 'Noite'

export const byPeriod = (tasks: Task[]) =>
  PERIODS.map((title) => ({
    title,
    tasks: tasks.filter((task) => periodOf(task) === title),
  })).filter((period) => period.tasks.length > 0)
