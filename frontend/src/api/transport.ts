import { ApiError } from './errors.ts'

const BASE = `${import.meta.env.VITE_API_URL ?? ''}/api/v1`
const OFFLINE =
  'Não foi possível concluir. Verifique a conexão e tente de novo.'

// O fetch da API, sem sessão: só o erro vira `ApiError` (ou `Error` sem rede).
export async function send(path: string, init: RequestInit) {
  const response = await fetch(`${BASE}${path}`, init).catch((error) => {
    if (error instanceof DOMException && error.name === 'AbortError') {
      throw error
    }
    throw new Error(OFFLINE)
  })
  if (response.ok) return response

  const problem = await response.json().catch(() => ({}))
  throw new ApiError(response.status, problem)
}

export const jsonInit = (method: string, body: unknown): RequestInit => ({
  method,
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify(body),
})
