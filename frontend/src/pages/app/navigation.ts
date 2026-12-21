import {
  ArrowLeftRight,
  CalendarCheck,
  CalendarDays,
  ClipboardList,
  FileText,
  Inbox,
  type LucideIcon,
  MessageCircle,
  PencilLine,
  Sun,
  UserRound,
  Users,
} from 'lucide-react'
import type { Role, Summary } from '../../api/care.ts'

export type Screen = { to: string; label: string; icon: LucideIcon }

export const SCREENS = {
  assistant: { to: '/', label: 'Assistente', icon: MessageCircle },
  agenda: { to: '/agenda', label: 'Agenda', icon: CalendarCheck },
  today: { to: '/hoje', label: 'Hoje', icon: Sun },
  schedule: { to: '/escala', label: 'Escala', icon: CalendarDays },
  inbox: { to: '/caixa-de-entrada', label: 'Caixa de entrada', icon: Inbox },
  handoff: {
    to: '/passagem-de-turno',
    label: 'Passagem de turno',
    icon: ArrowLeftRight,
  },
  plan: { to: '/plano', label: 'Plano de cuidados', icon: ClipboardList },
  report: { to: '/relatorio', label: 'Relatório', icon: FileText },
  people: { to: '/pessoas', label: 'Pessoas e acesso', icon: Users },
  patient: { to: '/paciente', label: 'Paciente', icon: UserRound },
  record: { to: '/registrar', label: 'Registrar', icon: PencilLine },
} satisfies Record<string, Screen>

// Ordem do menu (seção 5 do planejamento): no celular, os 4 primeiros ficam
// no menu inferior e o resto em "Mais".
export const NAV_BY_ROLE: Record<Role, Screen[]> = {
  caregiver: [
    SCREENS.assistant,
    SCREENS.agenda,
    SCREENS.schedule,
    SCREENS.inbox,
    SCREENS.today,
    SCREENS.handoff,
    SCREENS.plan,
  ],
  responsible: [
    SCREENS.assistant,
    SCREENS.today,
    SCREENS.schedule,
    SCREENS.inbox,
    SCREENS.plan,
    SCREENS.report,
    SCREENS.people,
    SCREENS.patient,
  ],
  family: [
    SCREENS.assistant,
    SCREENS.today,
    SCREENS.schedule,
    SCREENS.inbox,
    SCREENS.report,
    SCREENS.plan,
  ],
}

export type Shortcut = Screen & { detail: string; count?: string }

// Cartões de atalho do chat (seção 6.8), com os números do momento.
export function getShortcuts(role: Role, summary: Summary): Shortcut[] {
  const agenda = {
    ...SCREENS.agenda,
    count: `${summary.pending} pendentes`,
    detail: summary.late ? `${summary.late} atrasado` : 'Tudo no horário',
  }
  const inbox = {
    ...SCREENS.inbox,
    count: `${summary.unread} não lidas`,
    detail: 'Avisos e dúvidas',
  }
  const today = { ...SCREENS.today, detail: 'Resumo do dia' }
  const schedule = { ...SCREENS.schedule, detail: 'Próximos turnos' }
  const report = { ...SCREENS.report, detail: 'Para o médico' }

  if (role === 'caregiver') {
    return [
      agenda,
      { ...SCREENS.record, detail: 'Remédio, sinais, refeição' },
      { ...SCREENS.handoff, detail: 'Resumo do turno' },
      schedule,
    ]
  }
  if (role === 'responsible') {
    return [
      today,
      inbox,
      { ...SCREENS.plan, detail: 'Remédios e rotinas' },
      report,
    ]
  }
  return [today, inbox, report, schedule]
}
