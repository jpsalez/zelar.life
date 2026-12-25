type Problem = {
  code?: string
  detail?: string
  errors?: Record<string, string[]> // uma lista de mensagens por campo
  current?: unknown // em `conflict`, o que está gravado agora
}

const RETRY_LATER = 'Tente de novo em instantes.'

// Erro no formato da API: a `message` já vem em pt-BR.
export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly current: unknown

  constructor(status: number, problem: Problem) {
    const fields = Object.values(problem.errors ?? {}).flat()
    super(fields.join(' ') || problem.detail || RETRY_LATER)
    this.status = status
    this.code = problem.code ?? 'unknown'
    this.current = problem.current
  }
}

// O pedido não chegou ao servidor, ou a resposta não chegou ao aparelho.
export class NetworkError extends Error {}

// Recusa definitiva: repetir o mesmo pedido daria no mesmo. A falta de
// confirmação do e-mail não é: a fila espera a pessoa confirmar.
export const isRefusal = (error: unknown): error is ApiError =>
  error instanceof ApiError &&
  error.status < 500 &&
  ![401, 408, 426, 429].includes(error.status) &&
  error.code !== 'email_unconfirmed'

export const hasCode = (error: unknown, ...codes: string[]) =>
  error instanceof ApiError && codes.includes(error.code)

// O que está gravado agora, se o erro é de edição sobre uma versão antiga.
export const conflictOf = <T>(error: unknown) =>
  error instanceof ApiError && error.code === 'conflict'
    ? { current: error.current as T }
    : null

export const CHANGED_MEANWHILE = 'Isso mudou enquanto você editava.'

export const errorMessage = (error: unknown) =>
  error instanceof Error ? error.message : RETRY_LATER
