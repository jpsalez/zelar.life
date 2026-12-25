import {
  Check,
  CircleDot,
  Clock,
  CircleAlert,
  Hourglass,
  type LucideIcon,
  X,
} from 'lucide-react'
import type { ShiftStatus } from '../../../api/schedule.ts'

export const STATUS_LABELS: Record<ShiftStatus, string> = {
  scheduled: 'Agendado',
  awaiting_confirmation: 'Aguardando confirmação',
  not_started: 'Não iniciado',
  in_progress: 'Em andamento',
  canceled: 'Cancelado',
  done: 'Concluído',
  awaiting_approval: 'Aguardando aprovação do responsável',
}

export const STATUS_ICONS: Record<ShiftStatus, LucideIcon> = {
  scheduled: Clock,
  awaiting_confirmation: Hourglass,
  not_started: CircleAlert,
  in_progress: CircleDot,
  canceled: X,
  done: Check,
  awaiting_approval: Hourglass,
}
