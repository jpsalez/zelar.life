import {
  CalendarDays,
  ArrowRightLeft,
  CircleCheck,
  ClipboardList,
  FileText,
  Inbox,
  type LucideIcon,
  MessageCircle,
  Repeat,
  ShoppingCart,
  UserRound,
  Users,
} from 'lucide-react'
import type { Role } from '../../api/care.ts'

export type Screen = { to: string; label: string; icon: LucideIcon }

export const SCREENS = {
  assistant: { to: '/', label: 'Assistente', icon: MessageCircle },
  inbox: { to: '/caixa-de-entrada', label: 'Caixa de entrada', icon: Inbox },
  handoff: {
    to: '/passagem-de-turno',
    label: 'Passagem de turno',
    icon: ArrowRightLeft,
  },
  tasks: { to: '/tarefas', label: 'Tarefas', icon: CircleCheck },
  supplies: { to: '/reposicao', label: 'Reposição', icon: ShoppingCart },
  schedule: { to: '/escala', label: 'Escala', icon: CalendarDays },
  plan: { to: '/plano', label: 'Plano de cuidados', icon: ClipboardList },
  report: { to: '/relatorio', label: 'Relatório', icon: FileText },
  file: { to: '/ficha', label: 'Ficha', icon: UserRound },
  care: { to: '/familia', label: 'Família e cuidadores', icon: Users },
  switchPatient: { to: '/pacientes', label: 'Trocar paciente', icon: Repeat },
} satisfies Record<string, Screen>

// Na barra de baixo do celular; no menu lateral ficam as demais.
export const HOTBAR_SCREENS: Screen[] = [
  SCREENS.tasks,
  SCREENS.assistant,
  SCREENS.schedule,
]

// Ordem do menu (seção 5 do planejamento).
const FAMILY_NAV: Screen[] = [
  SCREENS.assistant,
  SCREENS.inbox,
  SCREENS.schedule,
  SCREENS.tasks,
  SCREENS.supplies,
  SCREENS.handoff,
  SCREENS.plan,
  SCREENS.report,
  SCREENS.file,
  SCREENS.care,
]

export const NAV_BY_ROLE: Record<Role, Screen[]> = {
  caregiver: [
    SCREENS.assistant,
    SCREENS.inbox,
    SCREENS.tasks,
    SCREENS.supplies,
    SCREENS.schedule,
    SCREENS.handoff,
    SCREENS.file,
    SCREENS.care,
    SCREENS.plan,
    SCREENS.report,
  ],
  responsible: FAMILY_NAV,
  family: FAMILY_NAV,
}
