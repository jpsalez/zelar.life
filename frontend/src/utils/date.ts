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

// "qua 17 dez"
export function formatDay(iso: string) {
  const parts = new Intl.DateTimeFormat('pt-BR', {
    weekday: 'short',
    day: 'numeric',
    month: 'short',
  }).formatToParts(parseISODate(iso))
  const part = (type: string) =>
    parts.find((found) => found.type === type)?.value.replace('.', '')
  return `${part('weekday')} ${part('day')} ${part('month')}`
}

// "08:05"
export function formatClock(date: Date) {
  return `${pad(date.getHours())}:${pad(date.getMinutes())}`
}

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
