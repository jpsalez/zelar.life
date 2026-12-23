import {
  Check,
  CircleDot,
  Clock,
  Hourglass,
  type LucideIcon,
} from 'lucide-react'
import type { ShiftStatus } from '../../../api/schedule.ts'

export const STATUS_LABELS: Record<ShiftStatus, string> = {
  scheduled: 'Agendado',
  in_progress: 'Em andamento',
  done: 'Concluído',
  awaiting_approval: 'Aguardando aprovação do responsável',
}

export const STATUS_ICONS: Record<ShiftStatus, LucideIcon> = {
  scheduled: Clock,
  in_progress: CircleDot,
  done: Check,
  awaiting_approval: Hourglass,
}
