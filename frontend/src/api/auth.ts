// Simulado até o back-end existir: as funções já têm a assinatura da API real,
// então só o corpo delas muda na integração.

export type User = { name: string; email: string; phone: string }

export type Invite = {
  inviterName: string
  patientName: string
  role: string
  email?: string
  valid: boolean
}

export type SignUpData = User & { password: string; inviteCode?: string }

const MAX_FAILED_ATTEMPTS = 5

const accounts = new Map<string, { user: User; password: string }>([
  [
    'carla@email.com',
    {
      user: {
        name: 'Carla Souza',
        email: 'carla@email.com',
        phone: '(11) 91234-5678',
      },
      password: 'zelar123',
    },
  ],
])

const invites = new Map<string, Invite>([
  [
    'demo',
    {
      inviterName: 'Ana',
      patientName: 'Dona Maria',
      role: 'Cuidadora',
      email: 'joana@email.com',
      valid: true,
    },
  ],
  [
    'expirado',
    {
      inviterName: 'Ana',
      patientName: 'Dona Maria',
      role: 'Cuidadora',
      valid: false,
    },
  ],
])

const failedAttempts = new Map<string, number>()
const SESSION_KEY = 'zelar-session'

const networkDelay = () => new Promise((resolve) => setTimeout(resolve, 600))

export async function signIn(email: string, password: string) {
  await networkDelay()
  const attempts = failedAttempts.get(email) ?? 0
  if (attempts >= MAX_FAILED_ATTEMPTS) {
    throw new Error('Muitas tentativas. Tente de novo em 15 minutos.')
  }

  const account = accounts.get(email)
  if (account?.password !== password) {
    failedAttempts.set(email, attempts + 1)
    throw new Error('E-mail ou senha incorretos.')
  }

  failedAttempts.delete(email)
  saveSession(account.user)
}

export async function signUp({ password, inviteCode, ...user }: SignUpData) {
  await networkDelay()
  if (accounts.has(user.email)) {
    throw new Error(
      'Já existe uma conta com esse e-mail. Entre com a sua senha.',
    )
  }

  accounts.set(user.email, { user, password })
  saveSession(user)
  if (inviteCode) invites.delete(inviteCode)
}

export async function getInvite(code: string) {
  await networkDelay()
  return invites.get(code) ?? null
}

export async function acceptInvite(code: string) {
  await networkDelay()
  invites.delete(code)
}

export async function requestPasswordReset(_email: string) {
  await networkDelay()
}

export const firstName = ({ name }: Pick<User, 'name'>) => name.split(' ')[0]

const saveSession = (user: User) =>
  localStorage.setItem(SESSION_KEY, JSON.stringify(user))

export function getCurrentUser(): User | null {
  try {
    return JSON.parse(localStorage.getItem(SESSION_KEY) ?? 'null')
  } catch {
    return null
  }
}

export function signOut() {
  localStorage.removeItem(SESSION_KEY)
}
