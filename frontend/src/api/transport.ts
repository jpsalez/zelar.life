import { setOnline } from '../offline/network.ts'
import { ApiError, NetworkError } from './errors.ts'

const BASE = `${import.meta.env.VITE_API_URL ?? ''}/api/v1`
export const UNREACHABLE =
  'Não foi possível concluir. Verifique a conexão e tente de novo.'
export const NEEDS_INTERNET = 'Precisa de internet.'

// O fetch da API, sem sessão: o erro vira `ApiError` ou, sem rede, `NetworkError`.
export async function send(path: string, init: RequestInit) {
  const response = await fetch(`${BASE}${path}`, init).catch((error) => {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error
    }
    setOnline(false)
    throw new NetworkError(navigator.onLine ? UNREACHABLE : NEEDS_INTERNET)
  })
  setOnline(true)
  if (response.ok) return response

  const problem = await response.json().catch(() => ({}))
  throw new ApiError(response.status, problem)
}

export const jsonInit = (method: string, body: unknown): RequestInit => ({
  method,
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify(body),
})
