import {
  CalendarDays,
  CircleCheck,
  ClipboardList,
  type LucideIcon,
  MessageCircle,
  Repeat,
  UserRound,
  Users,
} from 'lucide-react'
import type { Role } from '../../api/care.ts'

export type Screen = { to: string; label: string; icon: LucideIcon }

export const SCREENS = {
  assistant: { to: '/', label: 'Assistente', icon: MessageCircle },
  tasks: { to: '/tarefas', label: 'Tarefas', icon: CircleCheck },
  schedule: { to: '/escala', label: 'Escala', icon: CalendarDays },
  plan: { to: '/plano', label: 'Plano de cuidados', icon: ClipboardList },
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
  SCREENS.schedule,
  SCREENS.tasks,
  SCREENS.plan,
  SCREENS.file,
  SCREENS.care,
]

export const NAV_BY_ROLE: Record<Role, Screen[]> = {
  caregiver: [
    SCREENS.assistant,
    SCREENS.tasks,
    SCREENS.schedule,
    SCREENS.file,
    SCREENS.care,
    SCREENS.plan,
  ],
  responsible: FAMILY_NAV,
  family: FAMILY_NAV,
}
