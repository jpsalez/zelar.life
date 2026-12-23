import {
  CalendarDays,
  CircleCheck,
  ClipboardList,
  type LucideIcon,
  MessageCircle,
  Repeat,
  UserRound,
} from 'lucide-react'
import type { Role } from '../../api/care.ts'

export type Screen = { to: string; label: string; icon: LucideIcon }

export const SCREENS = {
  assistant: { to: '/', label: 'Assistente', icon: MessageCircle },
  tasks: { to: '/tarefas', label: 'Tarefas', icon: CircleCheck },
  schedule: { to: '/escala', label: 'Escala', icon: CalendarDays },
  plan: { to: '/plano', label: 'Plano de cuidados', icon: ClipboardList },
  patient: { to: '/paciente', label: 'Ficha e família', icon: UserRound },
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
  SCREENS.patient,
]

export const NAV_BY_ROLE: Record<Role, Screen[]> = {
  caregiver: [
    SCREENS.assistant,
    SCREENS.tasks,
    SCREENS.schedule,
    SCREENS.patient,
    SCREENS.plan,
  ],
  responsible: FAMILY_NAV,
  family: FAMILY_NAV,
}
