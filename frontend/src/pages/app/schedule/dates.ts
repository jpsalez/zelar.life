import type { Gap, Repeat, Shift } from '../../../api/schedule.ts'
import {
  addDays,
  atClock,
  calendarISO,
  formatClock,
  fromMinutes,
  parseISODate,
  toISODate,
} from '../../../utils/date.ts'

export type View = 'week' | 'month'

export const DAY_MINUTES = 24 * 60

// Índice = Date.getDay() (0 = domingo).
export const WEEKDAYS = ['dom', 'seg', 'ter', 'qua', 'qui', 'sex', 'sáb']

const MINUTE_MS = 60_000

const pad = (value: number) => String(value).padStart(2, '0')

export const weekStart = (iso: string) =>
  addDays(iso, -((parseISODate(iso).getDay() + 6) % 7))

const daysFrom = (start: string, count: number) =>
  Array.from({ length: count }, (_, index) => addDays(start, index))

// Os dias que a tela mostra: a semana, ou as semanas inteiras que cobrem o mês.
export function visibleDays(view: View, iso: string) {
  if (view === 'week') return daysFrom(weekStart(iso), 7)
  const first = new Date(parseISODate(iso).setDate(1))
  const lastDay = new Date(first.getFullYear(), first.getMonth() + 1, 0)
  const lead = (first.getDay() + 6) % 7
  const weeks = Math.ceil((lead + lastDay.getDate()) / 7)
  return daysFrom(weekStart(calendarISO(first)), weeks * 7)
}

// A semana anterior ou seguinte, ou o primeiro dia do mês anterior ou seguinte.
export function step(view: View, iso: string, direction: 1 | -1) {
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

const shortMonth = (iso: string) =>
  new Intl.DateTimeFormat('pt-BR', { month: 'short' })
    .format(parseISODate(iso))
    .replace('.', '')

// "21 – 27 dez", "28 dez – 3 jan" ou "dezembro 2026"
export function periodTitle(view: View, iso: string, days: string[]) {
  if (view === 'month') {
    return new Intl.DateTimeFormat('pt-BR', {
      month: 'long',
      year: 'numeric',
    }).format(parseISODate(iso))
  }
  const [first, last] = [days[0], days[6]]
  const sameMonth = shortMonth(first) === shortMonth(last)
  return sameMonth
    ? `${dayNumber(first)} – ${dayNumber(last)} ${shortMonth(last)}`
    : `${dayNumber(first)} ${shortMonth(first)} – ${dayNumber(last)} ${shortMonth(last)}`
}

export const isShift = (item: Shift | Gap): item is Shift => 'id' in item

export const clock = (iso: string) => formatClock(new Date(iso))

// A meia-noite que fecha uma faixa é "24:00".
export const endClock = (iso: string) =>
  clock(iso) === '00:00' ? '24:00' : clock(iso)

// "06:00–18:00", "20:00–24:00" ou "Dia todo".
export function rangeLabel({ start, end }: Gap) {
  const range = `${clock(start)}–${endClock(end)}`
  return range === '00:00–24:00' ? 'Dia todo' : range
}

// "Ter 22 · 06:00–18:00": o turno inteiro, mesmo que cruze a meia-noite.
export const periodLabel = (period: Gap) =>
  `${dayLabel(toISODate(new Date(period.start)))} · ${rangeLabel(period)}`

export const isPast = (iso: string) => new Date(iso) <= new Date()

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

export const segmentStart = ({ from }: Segment) => fromMinutes(from)

// "22:00 – 06:00": o fim real, quando o turno segue no dia seguinte.
export function segmentRange(segment: Segment) {
  const end =
    segment.kind === 'shift' && segment.continues
      ? clock(segment.shift.end)
      : fromMinutes(segment.to)
  return `${segmentStart(segment)} – ${end}`
}

// "06–18h", ou "06:30–18h" quando não é hora cheia.
export function compactRange(from: number, to: number) {
  const hour = (minutes: number) =>
    minutes % 60 ? fromMinutes(minutes) : pad(minutes / 60)
  return `${hour(from)}–${hour(to)}h`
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
