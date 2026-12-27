import { whenLoaded } from '../offline/outbox.ts'
import { atClock, toISODate, todayISO } from '../utils/date.ts'
import { NetworkError } from './errors.ts'
import {
  getHandoffDraft,
  getHandoffToReceive,
  type Handoff,
  type Pending,
} from './handoff.ts'
import { getTasks } from './records.ts'
import { getActiveShift } from './schedule.ts'
import { queuedShift } from './unsentShifts.ts'

// `local`: montada no aparelho; o resumo e quem recebe o servidor decide no
// envio.
export type Draft = Handoff & { local?: boolean }

async function localDraft(patientId: string): Promise<Draft> {
  const now = new Date()
  const shift = await getActiveShift()
  const start = shift?.startedAt ?? now.toISOString()
  const since = Date.parse(start) - 60_000 // o servidor compara por minuto
  const days = [...new Set([toISODate(new Date(start)), todayISO()])]
  const [lists, received] = await Promise.all([
    Promise.all(days.map((day) => getTasks(patientId, day).catch(() => []))),
    getHandoffToReceive(patientId).catch(() => null),
  ])
  const tasks = lists.flat()
  const due = tasks.flatMap(({ id, title, date, time, record }): Pending[] => {
    if (!time || record) return []
    const at = atClock(time, date)
    if (at.getTime() < since || at > now) return []
    return [{ id, title, dueAt: at.toISOString(), kind: 'task' }]
  })
  const carried = (received?.pending ?? []).filter(
    ({ id, kind, decision }) =>
      kind === 'task' &&
      decision?.decision !== 'wontDo' &&
      !tasks.some((task) => task.id === id && task.record) &&
      !due.some((pending) => pending.id === id),
  )
  return {
    id: '',
    from: '',
    to: null,
    shiftStart: start,
    shiftEnd: now.toISOString(),
    summary: '',
    pending: [...carried, ...due],
    planChanges: [],
    upcoming: [],
    closedBySystem: false,
    local: true,
  }
}

// Sem rede, ou com o início do turno ainda na fila, vale o que há no aparelho.
export async function getDraft(patientId: string): Promise<Draft> {
  await whenLoaded()
  if (!queuedShift()) {
    try {
      return await getHandoffDraft(patientId)
    } catch (error) {
      if (!(error instanceof NetworkError)) throw error
    }
  }
  return localDraft(patientId)
}
