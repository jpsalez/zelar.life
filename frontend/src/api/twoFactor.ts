import { api } from './http.ts'
import { restartSession, type Session } from './session.ts'

export type TwoFactorStatus = { enabled: boolean; recoveryCodesLeft: number }

// `secret` é a chave para digitar no aplicativo; `uri`, o conteúdo do QR.
export type TwoFactorSetup = { secret: string; uri: string }

type Enabled = { session: Session; recoveryCodes: string[] }

export type Proof = { password: string; code: string }

export const getTwoFactor = () => api<TwoFactorStatus>('/auth/two-factor')

export const setUpTwoFactor = (password: string) =>
  api<TwoFactorSetup>('/auth/two-factor/setup', {
    method: 'POST',
    body: { password },
  })

// Devolve os códigos de recuperação, que o servidor só mostra agora.
export const enableTwoFactor = async (code: string) =>
  (
    await restartSession<Enabled>(
      '/auth/two-factor/enable',
      { code },
      ({ session }) => session,
    )
  ).recoveryCodes

export async function disableTwoFactor(proof: Proof) {
  await restartSession<Session>(
    '/auth/two-factor/disable',
    proof,
    (session) => session,
  )
}

export const renewRecoveryCodes = async (proof: Proof) =>
  (
    await api<{ codes: string[] }>('/auth/two-factor/recovery-codes', {
      method: 'POST',
      body: proof,
    })
  ).codes
