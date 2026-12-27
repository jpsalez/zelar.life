import { api } from './http.ts'

const TIMEOUT_MS = 3000

// Nulo: o servidor não tem as chaves de notificação.
export const getDeviceKey = () =>
  api<{ publicKey: string | null }>('/devices/key')

export const registerDevice = (pushToken: string) =>
  api('/devices', {
    method: 'PUT',
    body: { pushToken, platform: 'web', appVersion: 'web' },
  })

// Com prazo: quem está saindo da conta não fica esperando a rede.
export const removeDevice = (pushToken: string) =>
  api(`/devices/${pushToken}`, {
    method: 'DELETE',
    signal: AbortSignal.timeout(TIMEOUT_MS),
  })
