import type { Role } from '../../../api/care.ts'
import type { UpcomingShift } from '../../../api/people.ts'
import { formatClock, formatInstant } from '../../../utils/date.ts'

// O que a pessoa pode fazer, em palavras do dia a dia.
export const ROLE_CHOICES: { value: Role; title: string; text: string }[] = [
  {
    value: 'family',
    title: 'Acompanhar',
    text: 'Vê o dia e registra o cuidado',
  },
  {
    value: 'caregiver',
    title: 'Cuidar em plantões',
    text: 'Faz plantões e registra o cuidado',
  },
  {
    value: 'responsible',
    title: 'Organizar o cuidado',
    text: 'Monta a escala, edita o plano e convida pessoas',
  },
]

const SUMMARIES: Record<Role, string> = {
  responsible: 'Organiza o cuidado',
  caregiver: 'Cuida em plantões',
  family: 'Acompanha',
}

export const describeRoles = (roles: Role[]) =>
  roles.map((role) => SUMMARIES[role]).join(' e ')

// "30 de dezembro"
export const formatDay = (iso: string) =>
  formatInstant(iso, { day: 'numeric', month: 'long' })

// "sáb., 26/12, 08:00 às 14:00"
export function formatShift({ start, end }: UpcomingShift) {
  const day = formatInstant(start, {
    weekday: 'short',
    day: '2-digit',
    month: '2-digit',
  })
  return `${day}, ${formatClock(new Date(start))} às ${formatClock(new Date(end))}`
}

export const telHref = (phone: string) => `tel:${phone.replace(/[^\d+]/g, '')}`
