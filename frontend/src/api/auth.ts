import { wipe } from '../offline/db.ts'
import { loadPatients, type Role } from './care.ts'
import { api, hasCode } from './http.ts'
import {
  clearSession,
  getCurrentUser,
  getRefreshToken,
  refreshSession,
  type Session,
  saveSession,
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

// As rotas sem sessão não passam pela renovação do token.
const post = (path: string, body: unknown) => send(path, jsonInit('POST', body))

async function openSession(path: string, body: unknown) {
  const response = await post(path, body)
  saveSession((await response.json()) as Session)
}

export const signIn = (email: string, password: string) =>
  openSession('/auth/sign-in', { email, password })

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
  await post('/auth/password-reset', { email })
}

export const firstName = ({ name }: Pick<User, 'name'>) => name.split(' ')[0]

const SIGN_OUT_TIMEOUT_MS = 5000

// A sessão só é apagada depois de o servidor revogar a renovação (a chamada
// pode precisar renovar o acesso antes). Sair apaga o que estava guardado no
// aparelho, inclusive a fila (spec 15): antes do pedido, para valer mesmo se a
// aba fechar na espera, e depois, pelo que alguma tela tenha guardado no meio.
// Se a limpeza falhar, fica marcada e é refeita na próxima abertura.
export async function signOut() {
  const refreshToken = getRefreshToken()
  await wipe().catch(() => {})
  try {
    if (refreshToken) {
      await api('/auth/sign-out', {
        method: 'POST',
        body: { refreshToken },
        signal: AbortSignal.timeout(SIGN_OUT_TIMEOUT_MS),
      })
    }
  } catch {
    // Sem alcançar o servidor, o aparelho sai assim mesmo.
  } finally {
    await wipe().catch(() => {})
    clearSession()
  }
}
