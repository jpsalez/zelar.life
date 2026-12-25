import { newId } from '../utils/id.ts'
import { ApiError } from './errors.ts'
import { onUserChange } from './session.ts'

// O id e a hora de uma escrita nascem uma vez por intenção: o reenvio depois de
// uma queda de rede repete os dois, e o servidor não grava duas vezes.
const pending = new Map<string, { id: string; at: string }>()

export async function withIntent<T>(
  intent: string,
  send: (id: string, at: string) => Promise<T>,
) {
  const kept = pending.get(intent) ?? {
    id: newId(),
    at: new Date().toISOString(),
  }
  pending.set(intent, kept)
  try {
    const result = await send(kept.id, kept.at)
    pending.delete(intent)
    return result
  } catch (error) {
    // Recusa do servidor: nada foi gravado, e a próxima tentativa é outra.
    if (error instanceof ApiError && error.status < 500) pending.delete(intent)
    throw error
  }
}

export const forgetIntent = (intent: string) => {
  pending.delete(intent)
}

onUserChange(() => pending.clear())
