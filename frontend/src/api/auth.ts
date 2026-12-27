import { wipe } from '../offline/db.ts'
import { leavePush } from '../offline/push.ts'
import { loadPatients, type Role } from './care.ts'
import { api, hasCode } from './http.ts'
import {
  clearSession,
  getCurrentUser,
  openSession,
  refreshSession,
  revokeSession,
  type User,
} from './session.ts'
import { jsonInit, send } from './transport.ts'

export { getCurrentUser, subscribeSession, type User } from './session.ts'

export type Invite = {
  invitedBy: string
  patientName: string
  roles: Role[]
  expiresAt: string
  status: 'pending' | 'used' | 'expired' | 'canceled' | 'declined'
  alreadyMember?: boolean // só vem para quem entrou: já faz parte do cuidado
}

export type SignUpData = Pick<User, 'name' | 'email' | 'phone'> & {
  password: string
  inviteCode?: string
}

// Devolve o pedido do segundo passo, se a conta tem verificação em duas etapas.
export const signIn = (email: string, password: string) =>
  openSession('/auth/sign-in', { email, password })

export const signInWithCode = (challenge: string, code: string) =>
  openSession('/auth/sign-in/two-factor', { challenge, code })

export const signUp = ({ inviteCode, ...data }: SignUpData) =>
  openSession('/auth/sign-up', {
    ...data,
    acceptedTerms: true,
    inviteCode: inviteCode || undefined,
  })

// Com o acesso vencido a rota responde como a quem não entrou, sem 401: quem
// está logado e não recebeu `alreadyMember` renova a sessão e repete.
async function readInvite(path: string) {
  if (!getCurrentUser()) return (await send(path, {})).json() as Promise<Invite>
  const invite = await api<Invite>(path)
  if (invite.alreadyMember !== undefined) return invite
  await refreshSession()
  return api<Invite>(path)
}

export async function getInvite(code: string) {
  try {
    return await readInvite(`/invitations/${encodeURIComponent(code)}`)
  } catch (error) {
    if (hasCode(error, 'not_found', 'invitation_invalid')) return null
    throw error
  }
}

export async function acceptInvite(code: string) {
  await api(`/invitations/${encodeURIComponent(code)}/accept`, {
    method: 'POST',
  })
  await loadPatients()
}

export const declineInvite = (code: string, note?: string) =>
  api(`/invitations/${encodeURIComponent(code)}/decline`, {
    method: 'POST',
    body: { note },
  })

export async function requestPasswordReset(email: string) {
  // Rota sem sessão: não passa pela renovação do token.
  await send('/auth/password-reset', jsonInit('POST', { email }))
}

// Trocar a senha encerra todas as sessões no servidor: a daqui sai junto. A
// fila do aparelho fica para quem entrar de novo com a mesma conta.
export async function resetPassword(token: string, password: string) {
  await send(
    '/auth/password-reset/confirm',
    jsonInit('POST', { token, password }),
  )
  clearSession()
}

export async function confirmEmail(token: string) {
  await send('/auth/confirm-email', jsonInit('POST', { token }))
}

export const resendConfirmation = () =>
  api('/auth/confirm-email/resend', { method: 'POST' })

export const firstName = ({ name }: Pick<User, 'name'>) => name.split(' ')[0]

// Sair apaga o que estava guardado no aparelho, inclusive a fila (spec 15):
// antes do pedido, para valer mesmo se a aba fechar na espera, e depois, pelo
// que alguma tela tenha guardado no meio. Se a limpeza falhar, fica marcada e é
// refeita na próxima abertura.
export async function signOut() {
  await wipe().catch(() => {})
  await leavePush().catch(() => {})
  await revokeSession()
  await wipe().catch(() => {})
  clearSession()
}
