// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.
import { addDays, todayISO } from '../utils/date.ts'
import {
  assertResponsible,
  type Role,
  removePatient,
  updatePatient,
} from './care.ts'
import { getSchedule, setCaregiver } from './schedule.ts'

export type Member = {
  id: string // o primeiro nome, o mesmo id da equipe na Escala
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
  code: string
  expired?: boolean // calculado ao listar
}

export type InvitationInput = Pick<
  Invitation,
  'name' | 'relation' | 'contact' | 'roles'
>

export type UpcomingShift = { start: string; end: string }

const INVITATION_DAYS = 7
const SHIFT_WINDOW_DAYS = 14
const DAY_MS = 24 * 60 * 60 * 1000

const latency = () => new Promise((resolve) => setTimeout(resolve, 300))
const inDays = (days: number) =>
  new Date(Date.now() + days * DAY_MS).toISOString()

const person = (
  name: string,
  relation: string,
  phone: string,
  roles: Role[],
  isYou = false,
): Member => ({
  id: name.split(' ')[0].toLowerCase(),
  name,
  relation,
  phone,
  roles,
  isYou,
})

const members: Record<string, Member[]> = {
  maria: [
    person(
      'Carla Souza',
      'Filha',
      '(11) 91234-5678',
      ['responsible', 'caregiver'],
      true,
    ),
    person('Ana Souza', 'Filha', '(11) 92222-3344', ['family']),
    person('Joana Silva', 'Cuidadora', '(11) 93333-5566', ['caregiver']),
    person('Marta Lima', 'Cuidadora', '(11) 94444-7788', ['caregiver']),
  ],
  jose: [
    person('Rui Pereira', 'Filho', '(11) 95555-1122', ['responsible']),
    person('Carla Souza', 'Cuidadora', '(11) 91234-5678', ['caregiver'], true),
    person('Rita Alves', 'Cuidadora', '(11) 96666-3344', ['caregiver']),
  ],
}

const invitations: Record<string, Invitation[]> = {
  maria: [
    {
      id: 'pedro',
      name: 'Pedro Souza',
      relation: 'Neto',
      roles: ['family'],
      contact: '(11) 97777-8899',
      expiresAt: inDays(5),
      code: 'pedro-7h2k',
    },
  ],
}

export function addMember(patientId: string, member: Member) {
  members[patientId] = [...(members[patientId] ?? []), member]
}

export async function listMembers(patientId: string) {
  await latency()
  return members[patientId] ?? []
}

export async function listInvitations(patientId: string) {
  await latency()
  const now = new Date().toISOString()
  return (invitations[patientId] ?? []).map((invitation) => ({
    ...invitation,
    expired: invitation.expiresAt < now,
  }))
}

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
    if (new Date(start) <= new Date()) continue
    byMember[caregiver.id] = [...(byMember[caregiver.id] ?? []), { start, end }]
  }
  return byMember
}

export async function createInvitation(
  patientId: string,
  input: InvitationInput,
) {
  await latency()
  assertResponsible(patientId)
  const invitation: Invitation = {
    ...input,
    id: crypto.randomUUID(),
    code: crypto.randomUUID().slice(0, 8),
    expiresAt: inDays(INVITATION_DAYS),
  }
  invitations[patientId] = [...(invitations[patientId] ?? []), invitation]
  return invitation
}

export async function resendInvitation(patientId: string, id: string) {
  await latency()
  assertResponsible(patientId)
  invitations[patientId] = invitations[patientId].map((invitation) =>
    invitation.id === id
      ? { ...invitation, expiresAt: inDays(INVITATION_DAYS) }
      : invitation,
  )
}

export async function cancelInvitation(patientId: string, id: string) {
  await latency()
  assertResponsible(patientId)
  invitations[patientId] = invitations[patientId].filter(
    (invitation) => invitation.id !== id,
  )
}

const memberOf = (patientId: string, memberId: string) => {
  const member = members[patientId]?.find(({ id }) => id === memberId)
  if (!member) throw new Error('Essa pessoa não faz mais parte do cuidado.')
  return member
}

const asCaregiver = ({ id, name }: Member) => ({ id, name: name.split(' ')[0] })

// Com papéis somados, o app usa o que mais pode.
const mainRole = (roles: Role[]) =>
  (['responsible', 'caregiver'] as const).find((role) =>
    roles.includes(role),
  ) ?? 'family'

export async function updateMemberRoles(
  patientId: string,
  memberId: string,
  roles: Role[],
) {
  await latency()
  assertResponsible(patientId)
  const member = memberOf(patientId, memberId)
  if (roles.length === 0) throw new Error('Escolha ao menos uma opção.')
  if (
    !roles.includes('responsible') &&
    isLastResponsible(member, members[patientId])
  ) {
    throw new Error('Sempre precisa haver um familiar responsável.')
  }
  setCaregiver(patientId, asCaregiver(member), roles.includes('caregiver'))
  members[patientId] = members[patientId].map((other) =>
    other.id === memberId ? { ...other, roles } : other,
  )
  if (member.isYou) updatePatient(patientId, { role: mainRole(roles) })
}

function dropMember(patientId: string, member: Member) {
  setCaregiver(patientId, asCaregiver(member), false)
  members[patientId] = members[patientId].filter(({ id }) => id !== member.id)
}

export async function removeMember(patientId: string, memberId: string) {
  await latency()
  assertResponsible(patientId)
  const member = memberOf(patientId, memberId)
  if (member.isYou) throw new Error('Para sair, use "Sair do cuidado".')
  dropMember(patientId, member)
}

export const isLastResponsible = (member: Member, team: Member[]) =>
  member.roles.includes('responsible') &&
  !team.some(
    (other) => other.id !== member.id && other.roles.includes('responsible'),
  )

export async function leaveCare(patientId: string) {
  await latency()
  const me = members[patientId]?.find(({ isYou }) => isYou)
  if (!me) return
  if (isLastResponsible(me, members[patientId])) {
    throw new Error('Sempre precisa haver um familiar responsável.')
  }
  dropMember(patientId, me)
  removePatient(patientId)
}
