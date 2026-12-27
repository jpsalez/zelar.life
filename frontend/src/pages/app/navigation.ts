import {
  ArrowRightLeft,
  Bell,
  CalendarDays,
  ClipboardList,
  FileText,
  ListChecks,
  type LucideIcon,
  MessageCircle,
  Repeat,
  ShoppingCart,
  UserRound,
  Users,
} from 'lucide-react'

export type Screen = { to: string; label: string; icon: LucideIcon }
export type NavGroup = { label: string; screens: Screen[] }

export const SCREENS = {
  assistant: { to: '/assistente', label: 'Assistente', icon: MessageCircle },
  tasks: { to: '/tarefas', label: 'Tarefas', icon: ListChecks },
  schedule: { to: '/escala', label: 'Escala', icon: CalendarDays },
  inbox: { to: '/caixa-de-entrada', label: 'Avisos', icon: Bell },
  handoff: {
    to: '/passagem-de-turno',
    label: 'Passagem de turno',
    icon: ArrowRightLeft,
  },
  plan: { to: '/plano', label: 'Plano de cuidados', icon: ClipboardList },
  supplies: { to: '/reposicao', label: 'Reposição', icon: ShoppingCart },
  report: { to: '/relatorio', label: 'Relatório', icon: FileText },
  file: { to: '/ficha', label: 'Ficha', icon: UserRound },
  care: { to: '/familia', label: 'Família e cuidadores', icon: Users },
  switchPatient: { to: '/pacientes', label: 'Trocar paciente', icon: Repeat },
} satisfies Record<string, Screen>

// Na barra de baixo do celular; no menu lateral ficam as demais.
export const HOTBAR_SCREENS: Screen[] = [
  SCREENS.assistant,
  SCREENS.tasks,
  SCREENS.schedule,
  SCREENS.inbox,
]

export const NAV_GROUPS: NavGroup[] = [
  {
    label: 'Dia a dia',
    screens: [...HOTBAR_SCREENS, SCREENS.handoff],
  },
  {
    label: 'Cuidado',
    screens: [SCREENS.plan, SCREENS.supplies, SCREENS.report],
  },
  { label: 'Pessoas', screens: [SCREENS.file, SCREENS.care] },
]

// As telas em que dá para falar ali mesmo; o nome vai junto da mensagem.
const TALK_SCREENS = [
  'tasks',
  'schedule',
  'inbox',
  'handoff',
  'plan',
  'supplies',
  'report',
  'file',
  'care',
] as const

export type TalkScreen = (typeof TALK_SCREENS)[number]

export const talkScreen = (pathname: string) =>
  TALK_SCREENS.find(
    (name) =>
      pathname === SCREENS[name].to ||
      pathname.startsWith(`${SCREENS[name].to}/`),
  )
