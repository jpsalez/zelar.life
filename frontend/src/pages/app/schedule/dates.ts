import type { Gap, Repeat, Shift } from '../../../api/schedule.ts'
import {
  addDays,
  atClock,
  calendarISO,
  clockNow,
  formatClock,
  formatLongDay,
  fromMinutes,
  parseISODate,
  toISODate,
  toMinutes,
} from '../../../utils/date.ts'

export type View = 'day' | 'week' | 'month'

export const DAY_MINUTES = 24 * 60

// Índice = Date.getDay() (0 = domingo).
export const WEEKDAYS = ['dom', 'seg', 'ter', 'qua', 'qui', 'sex', 'sáb']

const MINUTE_MS = 60_000

const pad = (value: number) => String(value).padStart(2, '0')

// A semana começa no domingo, como no Google Agenda em português.
export const weekStart = (iso: string) =>
  addDays(iso, -parseISODate(iso).getDay())

const daysFrom = (start: string, count: number) =>
  Array.from({ length: count }, (_, index) => addDays(start, index))

// Os dias que a tela busca: sete a partir do escolhido, para a semana abrir em
// hoje e não no que já passou; na visão Dia, a semana de calendário que aparece em
// cima; no mês, as semanas inteiras que o cobrem.
export function visibleDays(view: View, iso: string) {
  if (view === 'week') return daysFrom(iso, 7)
  if (view === 'day') return daysFrom(weekStart(iso), 7)
  const first = new Date(parseISODate(iso).setDate(1))
  const lastDay = new Date(first.getFullYear(), first.getMonth() + 1, 0)
  const weeks = Math.ceil((first.getDay() + lastDay.getDate()) / 7)
  return daysFrom(weekStart(calendarISO(first)), weeks * 7)
}

// O dia ou a semana anterior ou seguinte, ou o primeiro dia do mês anterior ou seguinte.
export function step(view: View, iso: string, direction: 1 | -1) {
  if (view === 'day') return addDays(iso, direction)
  if (view === 'week') return addDays(iso, direction * 7)
  const date = parseISODate(iso)
  date.setMonth(date.getMonth() + direction, 1)
  return calendarISO(date)
}

export const dayNumber = (iso: string) => parseISODate(iso).getDate()

// "Ter 22"
export function dayLabel(iso: string) {
  const weekday = WEEKDAYS[parseISODate(iso).getDay()]
  return `${weekday[0].toUpperCase()}${weekday.slice(1)} ${dayNumber(iso)}`
}

const formatMonth = (iso: string, month: 'short' | 'long') =>
  new Intl.DateTimeFormat('pt-BR', { month }).format(parseISODate(iso))

export const shortMonth = (iso: string) =>
  formatMonth(iso, 'short').replace('.', '')

export const monthName = (iso: string) => formatMonth(iso, 'long')

// "07", ou "06:30" quando não é hora cheia.
const hour = (minutes: number) =>
  minutes % 60 ? fromMinutes(minutes) : pad(minutes / 60)

// "07 às 19"
export const hoursLabel = (from: number, to: number) =>
  `${hour(from)} às ${hour(to)}`

// "Terça-feira, 22 de dezembro", "21 a 27 de dezembro", "28 dez a 3 jan" ou
// "dezembro de 2026"
export function periodTitle(view: View, iso: string, days: string[]) {
  if (view === 'day') return formatLongDay(iso)
  if (view === 'month') {
    return new Intl.DateTimeFormat('pt-BR', {
      month: 'long',
      year: 'numeric',
    }).format(parseISODate(iso))
  }
  const [first, last] = [days[0], days[6]]
  return shortMonth(first) === shortMonth(last)
    ? `${dayNumber(first)} a ${dayNumber(last)} de ${monthName(last)}`
    : `${dayNumber(first)} ${shortMonth(first)} a ${dayNumber(last)} ${shortMonth(last)}`
}

// O vago que já começou é coberto a partir da hora cheia de agora.
export function remainingGap({ start, end }: Gap): Gap {
  const hour = atClock(`${clockNow().slice(0, 2)}:00`).toISOString()
  return { start: Date.parse(start) < Date.parse(hour) ? hour : start, end }
}

export const isShift = (item: Shift | Gap): item is Shift => 'id' in item

export const clock = (iso: string) => formatClock(new Date(iso))

// A meia-noite que fecha uma faixa é "24:00".
export const endClock = (iso: string) =>
  clock(iso) === '00:00' ? '24:00' : clock(iso)

// "06 às 18", "20 às 24" ou "Dia todo".
export function rangeLabel({ start, end }: Gap) {
  const from = toMinutes(clock(start))
  const to = toMinutes(endClock(end))
  return from === 0 && to === DAY_MINUTES ? 'Dia todo' : hoursLabel(from, to)
}

// "Ter 22, 06 às 18": o turno inteiro, mesmo que cruze a meia-noite.
export const periodLabel = (period: Gap) =>
  `${dayLabel(toISODate(new Date(period.start)))}, ${rangeLabel(period)}`

// "seg e qua", "todo dia"...
export function repeatLabel(repeat: Repeat) {
  switch (repeat.kind) {
    case 'none':
      return 'não repete'
    case 'daily':
      return 'todo dia'
    case 'rotation':
      return `revezamento ${repeat.hoursOn}x${repeat.hoursOff}`
    case 'every_n_days':
      return `a cada ${repeat.every} dias`
    case 'weekdays': {
      const names = repeat.days.map((day) => WEEKDAYS[day])
      return names.length > 1
        ? `${names.slice(0, -1).join(', ')} e ${names.at(-1)}`
        : names[0]
    }
  }
}

// O pedaço de um turno ou de um vago que cai num dia, em minutos desde 00:00.
type SegmentSpan = {
  key: string
  from: number
  to: number
  continued: boolean // o turno veio da noite anterior
  continues: boolean // o turno segue no dia seguinte
}

export type Segment = SegmentSpan &
  ({ kind: 'shift'; shift: Shift } | { kind: 'gap'; gap: Gap })

// Os vagos que começam no dia (eles nunca cruzam a meia-noite).
export const gapsOnDay = (day: string, gaps: Gap[]) =>
  gaps.filter(({ start }) => toISODate(new Date(start)) === day)

export function daySegments(day: string, shifts: Shift[], gaps: Gap[]) {
  const dayStart = atClock('00:00', day).getTime()
  // Minutos inteiros: quem começa pelo botão tem segundos.
  const minutesOf = (iso: string) =>
    Math.floor((new Date(iso).getTime() - dayStart) / MINUTE_MS)

  const segments: Segment[] = []
  for (const item of [...shifts, ...gaps]) {
    const [from, to] = [minutesOf(item.start), minutesOf(item.end)]
    if (to <= 0 || from >= DAY_MINUTES) continue
    const span = {
      from: Math.max(0, from),
      to: Math.min(DAY_MINUTES, to),
      continued: from < 0,
      continues: to > DAY_MINUTES,
    }
    segments.push(
      isShift(item)
        ? { ...span, key: `${item.id}@${day}`, kind: 'shift', shift: item }
        : { ...span, key: `${item.start}@${day}`, kind: 'gap', gap: item },
    )
  }
  return segments.sort((a, b) => a.from - b.from)
}

type Placed = { segment: Segment; lane: number; lanes: number }

// O bloco mais baixo da grade ocupa meia hora (o `min-height` de `.slot`): o
// turno curto conta assim, para não cobrir o texto do seguinte.
const SHORTEST_BLOCK = 30
const bottomOf = ({ from, to }: Segment) => Math.max(to, from + SHORTEST_BLOCK)

// Divide a largura do dia entre os que se cruzam no horário. `segments` vem em
// ordem de início.
export function sideBySide(segments: Segment[]) {
  const placed: Placed[] = []
  let group: Placed[] = []
  let laneEnds: number[] = []
  for (const segment of segments) {
    if (laneEnds.every((end) => end <= segment.from)) {
      group = []
      laneEnds = []
    }
    const free = laneEnds.findIndex((end) => end <= segment.from)
    const lane = free === -1 ? laneEnds.length : free
    laneEnds[lane] = bottomOf(segment)
    const item = { segment, lane, lanes: 1 }
    group.push(item)
    placed.push(item)
    for (const member of group) member.lanes = laneEnds.length
  }
  return placed
}

// Na lista o turno aparece inteiro, com o fim real; o que veio da noite
// anterior só diz até quando vai.
export function listRange(segment: Segment) {
  if (segment.continued) return `até ${hour(segment.to)}`
  const to =
    segment.kind === 'shift' && segment.continues
      ? toMinutes(clock(segment.shift.end))
      : segment.to
  return hoursLabel(segment.from, to)
}

// Editar um turno cancela e cria outro: o que ficou no lugar do que se editava é
// o único que cruza o horário e mantém a pessoa ou o horário.
export function successorOf(old: Shift, shifts: Shift[]) {
  const candidates = shifts.filter(
    (shift) =>
      shift.status !== 'awaiting_approval' &&
      Date.parse(shift.start) < Date.parse(old.end) &&
      Date.parse(shift.end) > Date.parse(old.start) &&
      (shift.caregiver.id === old.caregiver.id ||
        (shift.start === old.start && shift.end === old.end)),
  )
  return candidates.length === 1 ? candidates[0] : null
}
