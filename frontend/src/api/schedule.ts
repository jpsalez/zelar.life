import { whenLoaded } from '../offline/outbox.ts'
import { remember } from '../offline/reads.ts'
import { getPatientList } from './care.ts'
import { NetworkError } from './errors.ts'
import { api } from './http.ts'
import { createOnce, withIntent } from './intent.ts'
import { getCurrentUser } from './session.ts'
import {
  ACTIVE_SHIFT,
  localShiftId,
  type QueuedEnd,
  type QueuedStart,
  queuedShift,
  sendStart,
} from './unsentShifts.ts'

export type ShiftStatus =
  | 'scheduled'
  | 'awaiting_confirmation'
  | 'not_started'
  | 'in_progress'
  | 'done'
  | 'canceled'
  | 'awaiting_approval' // pedido de "Me prontifico", ainda não é turno

export type Caregiver = { id: string; name: string }

export type Repeat =
  | { kind: 'none' }
  | { kind: 'daily' }
  | { kind: 'weekdays'; days: number[] } // 0 = domingo
  | { kind: 'rotation'; hoursOn: number; hoursOff: number } // 12x36
  | { kind: 'every_n_days'; every: number }

export type Shift = {
  id: string
  seriesId?: string
  caregiver: Caregiver
  start: string // ISO; `end` pode ser no dia seguinte
  end: string // em turno fora da escala e em aberto, é agora
  status: ShiftStatus
  repeat: Repeat
  until: string | null // última data da série; null = nunca
  note?: string
  agreementOnFile: boolean // acordo escrito arquivado (12x36)
  unscheduled: boolean // fora da escala: sem fim previsto
  version: number
}

// Um horário sem ninguém, sempre dentro de um dia.
export type Gap = { start: string; end: string }

export type ShiftInput = {
  caregiverId: string
  start: string
  end: string
  repeat: Repeat
  until: string | null
}

export type Scope = 'this' | 'following'

export type Schedule = { shifts: Shift[]; gaps: Gap[] }

export type ServerShift = Omit<Shift, 'end'> & {
  patientId: string
  end: string | null
  startedAt: string | null
  endedAt: string | null
}

type Agenda = {
  shifts: ServerShift[]
  open: (Gap & { patientId: string })[]
}

export type ShiftRequest = Gap & {
  id: string
  patientId: string
  from: Caregiver
}

export type ShiftWarning =
  'short_rest' | 'rotation_without_agreement' | 'over_44h' | 'overlap'

export type ActiveShift = { id: string; patientId: string; startedAt: string }

const base = (patientId: string) => `/patients/${patientId}`

export const toShifts = (shifts: ServerShift[]): Shift[] =>
  shifts
    .filter(({ status }) => status !== 'canceled')
    .map((shift) => ({
      ...shift,
      end: shift.end ?? shift.endedAt ?? new Date().toISOString(),
    }))

const requestAsShift = ({ id, from, start, end }: ShiftRequest): Shift => ({
  id,
  caregiver: from,
  start,
  end,
  status: 'awaiting_approval',
  repeat: { kind: 'none' },
  until: null,
  agreementOnFile: false,
  unscheduled: false,
  version: 0,
})

async function getFullSchedule(
  patientId: string,
  range: string,
): Promise<Schedule> {
  const schedule = await api<{ shifts: ServerShift[]; gaps: Gap[] }>(
    `${base(patientId)}/schedule?${range}`,
  )
  return { shifts: toShifts(schedule.shifts), gaps: schedule.gaps }
}

// Quem só cuida não vê a escala dos outros: vê a própria agenda e os vagos.
async function getOwnSchedule(
  patientId: string,
  range: string,
): Promise<Schedule> {
  const agenda = await api<Agenda>(`/me/agenda?${range}`)
  return {
    shifts: toShifts(
      agenda.shifts.filter((shift) => shift.patientId === patientId),
    ),
    gaps: agenda.open.filter((gap) => gap.patientId === patientId),
  }
}

// Os que a pessoa fez e os que ela decide como responsável.
export const getPendingRequests = () => api<ShiftRequest[]>('/me/requests')

// Os pedidos que o cuidador fez aparecem no lugar do vago.
async function withOwnRequests(
  patientId: string,
  { shifts, gaps }: Schedule,
): Promise<Schedule> {
  const requests = await getPendingRequests()
  const mine = requests.filter(
    (request) =>
      request.patientId === patientId &&
      request.from.id === getCurrentUser()?.id,
  )
  const isRequested = (gap: Gap) =>
    mine.some(({ start, end }) => start < gap.end && end > gap.start)

  return {
    shifts: shifts.concat(mine.map(requestAsShift)),
    gaps: gaps.filter((gap) => !isRequested(gap)),
  }
}

// `from` entra e `to` não: são as datas ("2026-12-21") do primeiro e do
// seguinte ao último dia. Os papéis somam: quem também é da família vê tudo.
export async function getSchedule(
  patientId: string,
  from: string,
  to: string,
): Promise<Schedule> {
  const roles =
    getPatientList().patients?.find(({ id }) => id === patientId)?.roles ?? []
  const range = `from=${from}&to=${to}`
  const onlyCares = roles.length === 1 && roles[0] === 'caregiver'
  const schedule = await (onlyCares ? getOwnSchedule : getFullSchedule)(
    patientId,
    range,
  )
  return roles.includes('caregiver') && !roles.includes('responsible')
    ? withOwnRequests(patientId, schedule)
    : schedule
}

export const getCaregivers = (patientId: string) =>
  api<Caregiver[]>(`${base(patientId)}/caregivers`)

// Cria o turno ou, com `editing`, troca aquele turno (`scope`: só ele ou ele e
// os próximos) pelo que veio no formulário.
export function saveShift(
  patientId: string,
  input: ShiftInput,
  editing?: Shift,
  scope: Scope = 'this',
) {
  const path = `${base(patientId)}/shifts`
  return editing
    ? api(`${path}/${editing.id}?scope=${scope}`, {
        method: 'PUT',
        // O PUT troca tudo: o que o formulário não mostra volta como veio.
        body: {
          ...input,
          note: editing.note,
          agreementOnFile: editing.agreementOnFile,
          version: editing.version,
        },
      })
    : createOnce(
        `${path}:${JSON.stringify(input)}`,
        (id) =>
          api<ServerShift[]>(path, { method: 'POST', body: { ...input, id } }),
        (shifts) => shifts.every(({ status }) => status === 'canceled'),
      )
}

export const cancelShift = (patientId: string, shiftId: string, scope: Scope) =>
  api(`${base(patientId)}/shifts/${shiftId}?scope=${scope}`, {
    method: 'DELETE',
  })

// Os avisos de jornada que aprovar o pedido criaria.
export const checkRequest = ({ patientId, from, start, end }: ShiftRequest) =>
  api<ShiftWarning[]>(`${base(patientId)}/shifts/check`, {
    method: 'POST',
    body: { caregiverId: from.id, start, end, repeat: { kind: 'none' } },
  })

// Com `following`, a série toda: os dias gerados depois já nascem confirmados.
export const confirmShift = (
  patientId: string,
  shiftId: string,
  scope: Scope,
) =>
  api(`${base(patientId)}/shifts/${shiftId}/confirm`, {
    method: 'POST',
    body: { scope },
  })

// "Não posso": o horário volta a ficar vago.
export const declineShift = (
  patientId: string,
  shiftId: string,
  scope: Scope,
) =>
  api(`${base(patientId)}/shifts/${shiftId}/decline?scope=${scope}`, {
    method: 'POST',
    body: {},
  })

type ShiftRequestStatus =
  'pending' | 'accepted' | 'declined' | 'canceled' | 'expired'

// O cuidador pede o horário; o responsável aprova. Devolve o id do pedido, para
// o "Desfazer".
export async function volunteerForGap(patientId: string, gap: Gap) {
  // Do vago que já começou, pede-se o que falta, a partir do minuto atual.
  const minute = Math.floor(Date.now() / 60_000) * 60_000
  const start = new Date(Math.max(Date.parse(gap.start), minute)).toISOString()
  const send = () =>
    withIntent(`gap:${patientId}:${gap.start}:${gap.end}`, (id) =>
      api<{ id: string; status: ShiftRequestStatus }>(
        `${base(patientId)}/shift-requests`,
        { method: 'POST', body: { id, start, end: gap.end } },
      ),
    )
  // O reenvio de um pedido cuja resposta se perdeu volta como ele está agora.
  let request = await send()
  if (request.status === 'canceled' || request.status === 'expired') {
    request = await send()
  }
  if (request.status === 'declined') {
    throw new Error('Seu pedido para este horário foi recusado.')
  }
  if (request.status === 'accepted') {
    throw new Error('Seu pedido para este horário já foi aceito.')
  }
  return request.id
}

export const cancelShiftRequest = (patientId: string, requestId: string) =>
  api(`${base(patientId)}/shift-requests/${requestId}`, { method: 'DELETE' })

type StartedShift = ServerShift & { startedAt: string }

// O que está na fila vale mais que o que o servidor ainda diz.
export async function getActiveShift(): Promise<ActiveShift | null> {
  await whenLoaded()
  const queued = queuedShift()
  if (queued && !queued.operation) {
    const { startedAt } = queued.payload as QueuedStart
    return { id: queued.id, patientId: queued.patientId, startedAt }
  }
  const ended = (queued?.payload as QueuedEnd | undefined)?.id
  try {
    const shift = await api<StartedShift | undefined>(ACTIVE_SHIFT)
    if (!shift) return null
    const id = localShiftId(shift.id, shift.startedAt)
    return ended === id || ended === shift.id ? null : { ...shift, id }
  } catch (error) {
    if (ended && error instanceof NetworkError) return null
    throw error
  }
}

export async function startShift(patientId: string): Promise<ActiveShift> {
  const send = () =>
    withIntent(`start:${patientId}`, async (id, at) => {
      const body = { id, startedAt: at, createdAt: at }
      const sent = await sendStart(patientId, body, () =>
        api<StartedShift>(`${base(patientId)}/shifts/start`, {
          method: 'POST',
          body,
          deviceTime: true,
        }),
      )
      if (sent && !sent.endedAt) await remember(ACTIVE_SHIFT, sent)
      return sent ?? { id, patientId, startedAt: at, endedAt: null }
    })
  const shift = await send()
  // Reenvio de um início cuja resposta se perdeu, de um turno já encerrado.
  return shift.endedAt ? send() : shift
}
