const pad = (value: number) => String(value).padStart(2, '0')

// O "hoje" e as horas são os do paciente; sem fuso informado, os do aparelho.
// As datas "2026-12-21" são de calendário e não mudam com o fuso.
let timeZone: string | undefined

export function setTimeZone(zone: string | undefined) {
  timeZone = zone
}

// O relógio de parede de um instante no fuso.
function wallClock(instant: Date, zone = timeZone) {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: zone,
    hourCycle: 'h23',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  }).formatToParts(instant)
  return Object.fromEntries(parts.map(({ type, value }) => [type, value]))
}

// O dia em que o instante cai.
export function toISODate(instant: Date, zone?: string) {
  const { year, month, day } = wallClock(instant, zone)
  return `${year}-${month}-${day}`
}

export const todayISO = (zone?: string) => toISODate(new Date(), zone)

// "08:05"
export function formatClock(instant: Date, zone?: string) {
  const { hour, minute } = wallClock(instant, zone)
  return `${hour}:${minute}`
}

// A hora de agora, "16:20".
export const clockNow = () => formatClock(new Date())

export const minutesOfDay = (instant: Date) => toMinutes(formatClock(instant))

// A data de calendário como `Date` à meia-noite, para o dia da semana e os nomes.
export function parseISODate(iso: string) {
  const [year, month, day] = iso.split('-').map(Number)
  return new Date(year, month - 1, day)
}

export const calendarISO = (date: Date) =>
  `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`

export function addDays(iso: string, days: number) {
  const date = parseISODate(iso)
  date.setDate(date.getDate() + days)
  return calendarISO(date)
}

export const toMinutes = (clock: string) => {
  const [hours, minutes] = clock.split(':').map(Number)
  return hours * 60 + minutes
}

export const fromMinutes = (minutes: number) =>
  `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`

// O instante em que o relógio do paciente marca `clock` no dia `day`.
export function atClock(clock: string, day = todayISO()) {
  const wanted = Date.parse(`${day}T${clock}:00Z`)
  // Campo ainda em branco no formulário.
  if (Number.isNaN(wanted)) return new Date(NaN)
  const offset = (time: number) => {
    const instant = new Date(time)
    return (
      Date.parse(`${toISODate(instant)}T${formatClock(instant)}:00Z`) - time
    )
  }
  // A segunda volta acerta os dias em que o horário de verão começa ou acaba.
  const guess = wanted - offset(wanted)
  return new Date(wanted - offset(guess))
}

// "20 de dezembro"
export const formatDayMonth = (iso: string) =>
  new Intl.DateTimeFormat('pt-BR', { day: 'numeric', month: 'long' }).format(
    parseISODate(iso),
  )

// "Hoje", "Ontem" ou "20 de dezembro"
export function dayName(iso: string, zone?: string) {
  const today = todayISO(zone)
  if (iso === today) return 'Hoje'
  if (iso === addDays(today, -1)) return 'Ontem'
  return formatDayMonth(iso)
}

// "Domingo, 20 de dezembro"
export function formatLongDay(iso: string) {
  const text = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'long',
    day: 'numeric',
    month: 'long',
  }).format(parseISODate(iso))
  return text[0].toUpperCase() + text.slice(1)
}

export type EffectiveChoice = 'now' | 'tomorrow'

// O começo de uma mudança no plano: agora ou a meia-noite de amanhã.
export function effectiveFromISO(choice: EffectiveChoice) {
  const start =
    choice === 'tomorrow'
      ? atClock('00:00', addDays(todayISO(), 1))
      : new Date()
  return start.toISOString()
}

export const isPast = (iso: string) => Date.parse(iso) <= Date.now()

// Um instante por extenso ou abreviado, conforme `options`.
export const formatInstant = (
  iso: string,
  options: Intl.DateTimeFormatOptions,
  zone = timeZone,
) => new Date(iso).toLocaleDateString('pt-BR', { ...options, timeZone: zone })

// "hoje, 14:02" ou "18 de dezembro, 09:15"
export function formatMoment(iso: string, zone?: string) {
  const moment = new Date(iso)
  const day =
    toISODate(moment, zone) === toISODate(new Date(), zone)
      ? 'hoje'
      : formatInstant(iso, { day: 'numeric', month: 'long' }, zone)
  return `${day}, ${formatClock(moment, zone)}`
}
