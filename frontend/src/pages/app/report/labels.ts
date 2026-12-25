import {
  ClipboardList,
  type LucideIcon,
  Stethoscope,
  TriangleAlert,
  Users,
} from 'lucide-react'
import type { ReportType } from '../../../api/reports.ts'
import {
  formatClock,
  formatInstant,
  parseISODate,
} from '../../../utils/date.ts'

type TypeInfo = {
  value: ReportType
  label: string
  text: string
  icon: LucideIcon
}

export const REPORT_TYPES: TypeInfo[] = [
  {
    value: 'doctor',
    label: 'Para o médico',
    text: 'Remédios, sinais e sintomas',
    icon: Stethoscope,
  },
  {
    value: 'family',
    label: 'Para a família',
    text: 'Como tem estado',
    icon: Users,
  },
  {
    value: 'care',
    label: 'Do cuidado',
    text: 'Turnos e tarefas',
    icon: ClipboardList,
  },
  {
    value: 'incidents',
    label: 'De ocorrências',
    text: 'Quedas e emergências',
    icon: TriangleAlert,
  },
]

export const typeLabel = (type: ReportType) =>
  REPORT_TYPES.find(({ value }) => value === type)?.label ?? ''

const formatDate = (iso: string) =>
  parseISODate(iso).toLocaleDateString('pt-BR', {
    day: 'numeric',
    month: 'short',
  })

export const formatPeriod = (from: string, to: string) =>
  `${formatDate(from)} – ${formatDate(to)}`

// "4 de dez., 09:05", no fuso do paciente.
export const formatWhen = (iso: string) =>
  `${formatInstant(iso, { day: 'numeric', month: 'short' })}, ${formatClock(new Date(iso))}`
