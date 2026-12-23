// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.
import {
  addDays,
  atClock,
  formatClock,
  parseISODate,
  toISODate,
  todayISO,
} from '../utils/date.ts'
import { firstName, getCurrentUser } from './auth.ts'

export type ShiftStatus =
  'scheduled' | 'in_progress' | 'done' | 'awaiting_approval'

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
  end: string
  status: ShiftStatus
  repeat: Repeat
  until: string | null // última data da série; null = nunca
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

// Uma série de turnos (ou um turno só, quando não repete). O turno de um dia é
// `${rule.id}@${data}`.
type Rule = {
  id: string
  caregiver: Caregiver
  first: string // primeira data
  startClock: string
  minutes: number
  repeat: Repeat
  until: string | null
  skipped: Set<string> // datas canceladas só neste turno
  pending: boolean // "Me prontifico" ainda sem aprovação
}

const DAY_MINUTES = 24 * 60
const MINUTE_MS = 60_000

const latency = () => new Promise((resolve) => setTimeout(resolve, 400))

const team: Record<string, Caregiver[]> = {
  maria: [
    { id: 'joana', name: 'Joana' },
    { id: 'carla', name: 'Carla' },
    { id: 'marta', name: 'Marta' },
  ],
  jose: [
    { id: 'carla', name: 'Carla' },
    { id: 'rita', name: 'Rita' },
  ],
}

function daily(
  caregiver: Caregiver,
  startClock: string,
  endClock: string,
  skipped: string[] = [],
): Rule {
  const start = atClock(startClock)
  const end = atClock(endClock)
  if (end <= start) end.setDate(end.getDate() + 1)
  return {
    id: crypto.randomUUID(),
    caregiver,
    first: addDays(todayISO(), -30),
    startClock,
    minutes: (end.getTime() - start.getTime()) / MINUTE_MS,
    repeat: { kind: 'daily' },
    until: null,
    skipped: new Set(skipped),
    pending: false,
  }
}

function nextSunday() {
  let date = addDays(todayISO(), 2)
  while (parseISODate(date).getDay() !== 0) date = addDays(date, 1)
  return date
}

// Dona Maria: vagos hoje à noite, amanhã de manhã e no próximo domingo.
// Seu José: um vago hoje à noite, para testar o "Me prontifico".
function seed(patientId: string) {
  const today = todayISO()
  if (patientId !== 'maria' && patientId !== 'jose') return []
  const [first, second, third] = team[patientId]

  if (patientId === 'maria') {
    return [
      daily(first, '06:00', '18:00', [addDays(today, 1), nextSunday()]),
      daily(third, '18:00', '22:00', [today, nextSunday()]),
      daily(second, '22:00', '06:00'),
    ]
  }
  return [
    daily(first, '08:00', '20:00'),
    daily(second, '20:00', '08:00', [today]),
  ]
}

const rules = new Map<string, Rule[]>()

function rulesOf(patientId: string) {
  const list = rules.get(patientId) ?? seed(patientId)
  rules.set(patientId, list)
  return list
}

function occursOn(rule: Rule, date: string) {
  const { first, until, skipped, repeat } = rule
  if (date < first || (until && date > until) || skipped.has(date)) return false

  const elapsedDays = Math.round(
    (parseISODate(date).getTime() - parseISODate(first).getTime()) /
      (DAY_MINUTES * MINUTE_MS),
  )
  switch (repeat.kind) {
    case 'none':
      return date === first
    case 'daily':
      return true
    case 'weekdays':
      return repeat.days.includes(parseISODate(date).getDay())
    case 'rotation':
      return elapsedDays % ((repeat.hoursOn + repeat.hoursOff) / 24) === 0
    case 'every_n_days':
      return elapsedDays % repeat.every === 0
  }
}

function toShift(rule: Rule, date: string): Shift {
  const start = atClock(rule.startClock, parseISODate(date))
  const end = new Date(start.getTime() + rule.minutes * MINUTE_MS)
  const now = new Date()
  const status = rule.pending
    ? 'awaiting_approval'
    : now >= end
      ? 'done'
      : now >= start
        ? 'in_progress'
        : 'scheduled'

  return {
    id: `${rule.id}@${date}`,
    seriesId: rule.repeat.kind === 'none' ? undefined : rule.id,
    caregiver: rule.caregiver,
    start: start.toISOString(),
    end: end.toISOString(),
    status,
    repeat: rule.repeat,
    until: rule.until,
  }
}

// Os intervalos do dia sem nenhum turno (nem pedido de "Me prontifico").
function gapsOn(day: string, shifts: Shift[]) {
  const dayStart = parseISODate(day).getTime()
  const covered = shifts
    .map(({ start, end }) => [
      Math.max(0, (new Date(start).getTime() - dayStart) / MINUTE_MS),
      Math.min(DAY_MINUTES, (new Date(end).getTime() - dayStart) / MINUTE_MS),
    ])
    .filter(([from, to]) => to > from)
    .sort(([a], [b]) => a - b)

  const gaps: Gap[] = []
  let cursor = 0
  for (const [from, to] of [...covered, [DAY_MINUTES, DAY_MINUTES]]) {
    if (from > cursor) {
      gaps.push({
        start: new Date(dayStart + cursor * MINUTE_MS).toISOString(),
        end: new Date(dayStart + from * MINUTE_MS).toISOString(),
      })
    }
    cursor = Math.max(cursor, to)
  }
  return gaps
}

// `from` entra e `to` não: são as datas ("2026-12-21") do primeiro e do
// seguinte ao último dia.
export async function getSchedule(
  patientId: string,
  from: string,
  to: string,
): Promise<Schedule> {
  await latency()
  const windowStart = parseISODate(from)
  const shifts: Shift[] = []
  const gaps: Gap[] = []

  // Começa um dia antes, para pegar o turno que vem da noite anterior.
  for (let date = addDays(from, -1); date < to; date = addDays(date, 1)) {
    for (const rule of rulesOf(patientId)) {
      if (!occursOn(rule, date)) continue
      const shift = toShift(rule, date)
      if (new Date(shift.end) > windowStart) shifts.push(shift)
    }
  }
  for (let date = from; date < to; date = addDays(date, 1)) {
    gaps.push(...gapsOn(date, shifts))
  }
  return { shifts: shifts.sort((a, b) => a.start.localeCompare(b.start)), gaps }
}

export async function getCaregivers(patientId: string) {
  await latency()
  return team[patientId] ?? []
}

// Entra ou sai da equipe. Quem sai deixa vagos os horários que ainda não
// começaram; o que já passou ou está em andamento continua registrado.
export function setCaregiver(
  patientId: string,
  caregiver: Caregiver,
  active: boolean,
) {
  // Semeia antes de mexer na equipe, de onde as séries iniciais saem.
  const list = rulesOf(patientId)
  const current = team[patientId] ?? []
  if (active) {
    if (current.every(({ id }) => id !== caregiver.id)) {
      team[patientId] = [...current, caregiver]
    }
    return
  }
  for (const rule of list) {
    if (rule.caregiver.id !== caregiver.id) continue
    const startedToday = atClock(rule.startClock) <= new Date()
    const last = startedToday ? todayISO() : addDays(todayISO(), -1)
    if (!rule.until || rule.until > last) rule.until = last
  }
  team[patientId] = current.filter(({ id }) => id !== caregiver.id)
}

// Tira o turno `shiftId` da série (ou a série toda, se não repete).
function removeShift(patientId: string, shiftId: string, scope: Scope) {
  const list = rulesOf(patientId)
  const [ruleId, date] = shiftId.split('@')
  const rule = list.find(({ id }) => id === ruleId)
  if (!rule) return

  if (
    rule.repeat.kind === 'none' ||
    (scope === 'following' && date <= rule.first)
  ) {
    list.splice(list.indexOf(rule), 1)
  } else if (scope === 'this') {
    rule.skipped.add(date)
  } else {
    rule.until = addDays(date, -1)
  }
}

function addRule(
  patientId: string,
  caregiver: Caregiver,
  start: Date,
  end: Date,
  repeat: Repeat,
  until: string | null,
  pending = false,
) {
  const rule: Rule = {
    id: crypto.randomUUID(),
    caregiver,
    first: toISODate(start),
    startClock: formatClock(start),
    minutes: (end.getTime() - start.getTime()) / MINUTE_MS,
    repeat,
    until,
    skipped: new Set(),
    pending,
  }
  rulesOf(patientId).push(rule)
  return `${rule.id}@${rule.first}`
}

// Cria o turno ou, com `shiftId`, troca aquele turno (`scope`: só ele ou ele e
// os próximos) pelo que veio no formulário.
export async function saveShift(
  patientId: string,
  input: ShiftInput,
  shiftId?: string,
  scope: Scope = 'this',
) {
  await latency()
  const caregiver = team[patientId]?.find(({ id }) => id === input.caregiverId)
  if (!caregiver) throw new Error('Escolha quem vai cuidar.')

  if (shiftId) removeShift(patientId, shiftId, scope)
  addRule(
    patientId,
    caregiver,
    new Date(input.start),
    new Date(input.end),
    input.repeat,
    input.until,
  )
}

export async function cancelShift(
  patientId: string,
  shiftId: string,
  scope: Scope,
) {
  await latency()
  removeShift(patientId, shiftId, scope)
}

// O cuidador pede o horário; o responsável aprova. Devolve
// o id do turno pedido, para o "Desfazer".
export async function volunteerForGap(patientId: string, gap: Gap) {
  await latency()
  const user = getCurrentUser()
  const me = team[patientId]?.find(
    ({ name }) => user && name === firstName(user),
  )
  if (!me) throw new Error('Você não faz parte da equipe deste paciente.')
  return addRule(
    patientId,
    me,
    new Date(gap.start),
    new Date(gap.end),
    { kind: 'none' },
    null,
    true,
  )
}
