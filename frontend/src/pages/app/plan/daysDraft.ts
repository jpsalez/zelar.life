import type { Days } from '../../../api/plan.ts'
import { todayISO } from '../../../utils/date.ts'

export function daysOfKind(kind: Days['kind']): Days {
  if (kind === 'weekdays') return { kind, days: [1, 2, 3, 4, 5] }
  if (kind === 'every_n_days') return { kind, every: 2, from: todayISO() }
  if (kind === 'once') return { kind, date: todayISO() }
  return { kind }
}

// O que falta nos dias, ou null se está completo.
export function validateDays(days: Days) {
  if (days.kind === 'weekdays' && days.days.length === 0) {
    return 'Escolha ao menos um dia da semana.'
  }
  if (days.kind === 'every_n_days' && !(days.every >= 2)) {
    return 'Em "a cada N dias", N precisa ser 2 ou mais.'
  }
  if (days.kind === 'once' && !(days.date >= todayISO())) {
    return 'Escolha o dia, de hoje em diante.'
  }
  return null
}
