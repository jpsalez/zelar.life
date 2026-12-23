const pad = (value: number) => String(value).padStart(2, '0')

export function toISODate(date: Date) {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`
}

export const todayISO = () => toISODate(new Date())

export function parseISODate(iso: string) {
  const [year, month, day] = iso.split('-').map(Number)
  return new Date(year, month - 1, day)
}

export function addDays(iso: string, days: number) {
  const date = parseISODate(iso)
  date.setDate(date.getDate() + days)
  return toISODate(date)
}

// "08:05"
export function formatClock(date: Date) {
  return `${pad(date.getHours())}:${pad(date.getMinutes())}`
}

// A hora de agora, "16:20".
export const clockNow = () => formatClock(new Date())

export const toMinutes = (clock: string) => {
  const [hours, minutes] = clock.split(':').map(Number)
  return hours * 60 + minutes
}

export const fromMinutes = (minutes: number) =>
  `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`

// O dia `day` (hoje, por padrão) às "08:05".
export function atClock(clock: string, day = new Date()) {
  const moment = new Date(day)
  moment.setHours(0, toMinutes(clock), 0, 0)
  return moment
}

export function addMinutes(day: Date, clock: string, minutes: number) {
  return atClock(fromMinutes(toMinutes(clock) + minutes), day)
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
  const start = new Date()
  if (choice === 'tomorrow') {
    start.setDate(start.getDate() + 1)
    start.setHours(0, 0, 0, 0)
  }
  return start.toISOString()
}

// "hoje, 14:02" ou "18 de dezembro, 09:15"
export function formatMoment(iso: string) {
  const moment = new Date(iso)
  const clock = moment.toLocaleTimeString('pt-BR', {
    hour: '2-digit',
    minute: '2-digit',
  })
  const day =
    moment.toDateString() === new Date().toDateString()
      ? 'hoje'
      : moment.toLocaleDateString('pt-BR', { day: 'numeric', month: 'long' })
  return `${day}, ${clock}`
}
