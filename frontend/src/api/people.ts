import { addDays, todayISO } from '../utils/date.ts'
import { loadPatients, type Role } from './care.ts'
import { api } from './http.ts'
import { getSchedule } from './schedule.ts'

export type Member = {
  id: string // o id da conta, o mesmo da equipe na Escala
  name: string
  relation: string
  phone: string
  roles: Role[]
  isYou: boolean
}

export type Invitation = {
  id: string
  name: string
  relation: string
  roles: Role[]
  contact: string // telefone ou e-mail
  expiresAt: string
  expired: boolean
  code?: string // só ao criar e ao reenviar
}

export type InvitationInput = Pick<
  Invitation,
  'name' | 'relation' | 'contact' | 'roles'
>

export type UpcomingShift = { start: string; end: string }

const SHIFT_WINDOW_DAYS = 14

const base = (patientId: string) => `/patients/${patientId}`

export const listMembers = (patientId: string) =>
  api<Member[]>(`${base(patientId)}/members`)

export const listInvitations = (patientId: string) =>
  api<Invitation[]>(`${base(patientId)}/invitations`)

// Os plantões das próximas duas semanas, por pessoa.
export async function getUpcomingShifts(patientId: string) {
  const today = todayISO()
  const { shifts } = await getSchedule(
    patientId,
    today,
    addDays(today, SHIFT_WINDOW_DAYS),
  )
  const byMember: Record<string, UpcomingShift[]> = {}
  for (const { caregiver, start, end } of shifts) {
    if (!end || new Date(start) <= new Date()) continue
    byMember[caregiver.id] = [...(byMember[caregiver.id] ?? []), { start, end }]
  }
  return byMember
}

export const createInvitation = (patientId: string, input: InvitationInput) =>
  api<Invitation>(`${base(patientId)}/invitations`, {
    method: 'POST',
    body: input,
  })

export const resendInvitation = (patientId: string, id: string) =>
  api<Invitation>(`${base(patientId)}/invitations/${id}/resend`, {
    method: 'POST',
  })

export const cancelInvitation = (patientId: string, id: string) =>
  api(`${base(patientId)}/invitations/${id}`, { method: 'DELETE' })

export async function updateMemberRoles(
  patientId: string,
  memberId: string,
  roles: Role[],
) {
  await api(`${base(patientId)}/members/${memberId}/roles`, {
    method: 'PUT',
    body: { roles },
  })
  await loadPatients()
}

export const removeMember = (patientId: string, memberId: string) =>
  api(`${base(patientId)}/members/${memberId}`, { method: 'DELETE' })

export const isLastResponsible = (member: Member, team: Member[]) =>
  member.roles.includes('responsible') &&
  !team.some(
    (other) => other.id !== member.id && other.roles.includes('responsible'),
  )

export async function leaveCare(patientId: string) {
  await api(`${base(patientId)}/leave`, { method: 'POST' })
  await loadPatients()
}
