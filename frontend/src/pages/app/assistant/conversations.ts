import { useSyncExternalStore } from 'react'
import type { Message } from '../../../api/assistant.ts'
import { onUserChange } from '../../../api/session.ts'

// A conversa de cada paciente nesta abertura do app. Fica aqui, e não na tela,
// para o envio em andamento ter onde terminar (ou falhar) depois de o painel
// fechar ou de a pessoa mudar de tela.
type Conversation = {
  messages: Message[]
  sending: string[] // ids das mensagens sem resposta ainda
}

const EMPTY: Conversation = { messages: [], sending: [] }
const conversations = new Map<string, Conversation>()
const listeners = new Set<() => void>()

const notify = () => listeners.forEach((listener) => listener())

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

onUserChange(() => {
  conversations.clear()
  notify()
})

const read = (patientId: string) => conversations.get(patientId) ?? EMPTY

export function updateConversation(
  patientId: string,
  change: (current: Conversation) => Partial<Conversation>,
) {
  const current = read(patientId)
  conversations.set(patientId, { ...current, ...change(current) })
  notify()
}

export const useStoredConversation = (patientId: string) =>
  useSyncExternalStore(subscribe, () => read(patientId))
