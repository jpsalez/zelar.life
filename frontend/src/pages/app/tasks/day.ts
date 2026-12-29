import type { Task } from '../../../api/records.ts'
import { addDays, atClock, clockNow, toMinutes } from '../../../utils/date.ts'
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

const RETRY_MS = 60_000
const MAX_WAIT_MS = 86_400_000 // acima de uns 24 dias o `setTimeout` estoura

// Os instantes em que o relógio muda a tarefa: entra no "Agora", atrasa (quem
// diz é o servidor) ou libera a dose "se necessário".
function changesOf(task: Task, now: number) {
  const { status, date, time, windowEnd = time, asNeeded } = task
  if (asNeeded?.availableFrom) return [Date.parse(asNeeded.availableFrom)]
  if (status !== 'pending' || !time || !windowEnd) return []
  const soon = atClock(time, date).getTime() - SOON_MINUTES * 60_000
  // A janela que passa da meia-noite termina no dia seguinte.
  const endDay = windowEnd < time ? addDays(date, 1) : date
  const late =
    atClock(windowEnd, endDay).getTime() + task.lateToleranceMinutes * 60_000
  // Vencida e ainda pendente (os relógios diferem): pergunta de novo em breve.
  return [soon, late > now ? late : now + RETRY_MS]
}

// Quanto falta para a próxima mudança; `undefined` se não há.
export function msToNextChange(tasks: Task[], now = Date.now()) {
  const next = Math.min(
    ...tasks
      .flatMap((task) => changesOf(task, now))
      .filter((moment) => moment > now),
  )
  // Um segundo de folga: o atraso só vale depois do limite.
  return Number.isFinite(next)
    ? Math.min(next - now + 1000, MAX_WAIT_MS)
    : undefined
}

const PERIODS = ['Manhã', 'Tarde', 'Noite']

const periodOf = ({ time = '' }: Task) =>
  time < '12:00' ? 'Manhã' : time < '18:00' ? 'Tarde' : 'Noite'

export const byPeriod = (tasks: Task[]) =>
  PERIODS.map((title) => ({
    title,
    tasks: tasks.filter((task) => periodOf(task) === title),
  })).filter((period) => period.tasks.length > 0)
