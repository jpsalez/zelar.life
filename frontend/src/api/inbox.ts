import { api } from './http.ts'

export type InboxKind =
  | 'request_answered'
  | 'volunteer_requested'
  | 'shift_assigned'
  | 'shift_changed'
  | 'shift_off_schedule'
  | 'question'
  | 'question_answered'
  | 'plan_changed'
  | 'medication_changed'
  | 'incident'
  | 'family_joined'
  | 'family_changed'
  | 'medication_missed'
  | 'record_to_check'
  | 'care_signal'
  | 'dose_reminder'
  | 'late_medication'
  | 'late_routine'
  | 'late_vitals'
  | 'late_group'
  | 'shift_reminder'
  | 'shift_unconfirmed'
  | 'late_shift_start'
  | 'shift_vacant'
  | 'daily_summary'
  | 'emergency'
  | 'private_note'
  | 'supply_item'

export type InboxAction =
  | 'approve'
  | 'reject'
  | 'confirm_shift'
  | 'decline_shift'
  | 'reply'
  | 'confirm_change'
  | 'mark_important'
  | 'dismiss'
  | 'view'
  | 'volunteer'
  | 'start_shift'
  | 'confirm_following' // só no dia de uma série
  | 'buy' // "Eu compro", no item urgente da Reposição
  | 'arrived'

export type InboxItem = {
  id: string
  patientId: string
  kind: InboxKind
  title: string
  detail: string
  happenedAt: string
  read: boolean
  pending: boolean // exige ação; só sai ao resolver
  actions: InboxAction[] // a primeira é a principal
  subjectId: string // a dúvida, o relato... de que o aviso fala
  link: string
  requestId?: string // o pedido de "Me prontifico"
  outcome?: string // "Você aprovou às 10:02"
  children?: InboxItem[] // 3 ou mais iguais vêm num item só
}

export type InboxFilter = 'all' | 'pending' | 'alerts'

export const getInbox = (filter: InboxFilter, patientId = '') => {
  const patient = patientId ? `&patientId=${patientId}` : ''
  return api<InboxItem[]>(`/inbox?filter=${filter}${patient}`)
}

export const getPendingCount = async () =>
  (await api<{ count: number }>('/inbox/pending-count')).count

export const markRead = (itemId: string) =>
  api(`/inbox/${itemId}/read`, { method: 'POST' })

export const markAllRead = (patientId = '') =>
  api(`/inbox/read-all${patientId ? `?patientId=${patientId}` : ''}`, {
    method: 'POST',
  })

// Repetir a mesma ação no mesmo item não a executa de novo.
export const performAction = (
  itemId: string,
  action: InboxAction,
  text?: string,
) =>
  api<InboxItem>(`/inbox/${itemId}/actions`, {
    method: 'POST',
    body: { action, text },
  })

export const undoAction = (itemId: string) =>
  api<InboxItem>(`/inbox/${itemId}/undo`, { method: 'POST' })
