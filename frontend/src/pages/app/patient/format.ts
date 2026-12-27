import type { Role } from '../../../api/care.ts'
import type { UpcomingShift } from '../../../api/people.ts'
import type { Shift } from '../../../api/schedule.ts'
import {
  formatClock,
  formatInstant,
  formatLongDay,
  todayISO,
  toISODate,
} from '../../../utils/date.ts'

const OTHER = 'Outro'
export const FAMILY_RELATIONS = [
  'Filha',
  'Filho',
  'Neta',
  'Neto',
  'Esposa',
  'Esposo',
  OTHER,
]
export const PROFESSIONAL_RELATIONS = [
  'Cuidadora',
  'Cuidador',
  'Enfermeira',
  'Enfermeiro',
  'Técnica de enfermagem',
  'Técnico de enfermagem',
  OTHER,
]

// Quem passa de um grupo para o outro continua com o parentesco, ou a função,
// guardado: não é o que se mostra.
export function relationLabel(roles: Role[], relation: string) {
  const known = (list: string[]) =>
    relation !== OTHER && list.includes(relation)
  if (!roles.includes('family')) {
    return known(PROFESSIONAL_RELATIONS) ? relation : 'Profissional'
  }
  return known(PROFESSIONAL_RELATIONS) ? 'Da família' : relation
}

// Os papéis que o convite e o detalhe mandam.
export const toRoles = (family: boolean, organizes: boolean): Role[] => [
  ...(organizes ? (['responsible'] as const) : []),
  ...(family ? (['family'] as const) : []),
  'caregiver',
]

// O que a pessoa vai poder fazer, em palavras do dia a dia.
export function describeAbilities(roles: Role[]) {
  const organizes = roles.includes('responsible')
  const abilities = [
    'registrar o cuidado',
    'fazer plantões',
    ...(organizes || roles.includes('family') ? ['gerar relatórios'] : []),
    ...(organizes ? ['organizar a escala e o plano'] : []),
  ]
  return `${abilities.slice(0, -1).join(', ')} e ${abilities.at(-1)}`
}

// "30 de dezembro"
export const formatDay = (iso: string) =>
  formatInstant(iso, { day: 'numeric', month: 'long' })

// { day: "Hoje", hours: "08:00 às 14:00" }
export function formatShift({ start, end }: UpcomingShift) {
  const day = toISODate(new Date(start))
  return {
    day: day === todayISO() ? 'Hoje' : formatLongDay(day).replace('-feira', ''),
    hours: `${formatClock(new Date(start))} às ${formatClock(new Date(end))}`,
  }
}

// O que vem depois do parentesco, se houver: o turno de agora, o de mais tarde
// ou quem organiza.
export function describePresence(
  roles: Role[],
  current?: Shift,
  next?: UpcomingShift,
) {
  if (current?.unscheduled) return 'em turno'
  if (current) return `em turno até ${formatClock(new Date(current.end))}`
  if (next && toISODate(new Date(next.start)) === todayISO()) {
    return `entra às ${formatClock(new Date(next.start))}`
  }
  return roles.includes('responsible') ? 'organiza o cuidado' : undefined
}

export const telHref = (phone: string) => `tel:${phone.replace(/[^\d+]/g, '')}`
