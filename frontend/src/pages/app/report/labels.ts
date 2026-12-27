import type { ReportType } from '../../../api/reports.ts'
import {
  formatClock,
  formatInstant,
  parseISODate,
} from '../../../utils/date.ts'

export const TITLE = 'Relatório'
export const NEW_LABEL = 'Novo relatório'

type TypeInfo = { value: ReportType; label: string; text: string }

export const REPORT_TYPES: TypeInfo[] = [
  {
    value: 'doctor',
    label: 'Para o médico',
    text: 'Remédios, sinais e sintomas',
  },
  {
    value: 'family',
    label: 'Para a família',
    text: 'Como tem estado',
  },
  {
    value: 'care',
    label: 'Do cuidado',
    text: 'Turnos e tarefas',
  },
  {
    value: 'incidents',
    label: 'De ocorrências',
    text: 'Quedas e emergências',
  },
]

export const typeLabel = (type: ReportType) =>
  REPORT_TYPES.find(({ value }) => value === type)?.label ?? ''

const formatDate = (iso: string) =>
  parseISODate(iso).toLocaleDateString('pt-BR', {
    day: 'numeric',
    month: 'long',
  })

// "1 a 26 de dezembro" ou "28 de novembro a 4 de dezembro"
export function formatPeriod(from: string, to: string) {
  if (from === to) return formatDate(to)
  const sameMonth = from.slice(0, 7) === to.slice(0, 7)
  const start = sameMonth ? parseISODate(from).getDate() : formatDate(from)
  return `${start} a ${formatDate(to)}`
}

// "4 de dez., 09:05", no fuso do paciente.
export const formatWhen = (iso: string) =>
  `${formatInstant(iso, { day: 'numeric', month: 'short' })}, ${formatClock(new Date(iso))}`
