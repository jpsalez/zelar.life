import { type OutboxItem, putItem } from '../offline/outbox.ts'
import { api } from './http.ts'

export type AgentAction = {
  agent: string
  summary: string
  details: string[]
  source?: { label: string; to: string }
}

export type PlanChange = { title: string; before: string; after: string }

export type Saved = {
  kind: 'record' | 'note' | 'supply' | 'fact' | 'handoffNote'
  title: string
  detail: string
}

// `resolved` guarda o que a pessoa fez no cartão da mensagem. "undone" é o
// "Desfazer" do que o agente salvou, que vale em qualquer resposta.
type Card<Kind, Resolved, Fields = object> = Fields & {
  kind: Kind
  resolved?: Resolved | 'undone'
}

export type Reply = {
  text: string
  saved?: Saved[]
  action?: AgentAction
  emergency?: { id: string }
  invitationCode?: string // só na resposta da confirmação de um convite
  invitationEmailed?: boolean // o Zelar já mandou o link por e-mail
  reportId?: string // o relatório que a confirmação gerou
} & (
  | { kind?: undefined; resolved?: 'undone' }
  | Card<'confirm', 'confirmed' | 'cancelled', { change: PlanChange }>
  // Na escolha, `resolved` é o texto da opção tocada.
  | Card<'choice', string, { question: string; options: string[] }>
  // "asking" só existe neste aparelho; "sent" vem gravado do servidor.
  | Card<'no-permission', 'asking' | 'sent', { suggestion: string }>
  | Card<
      'rewrite',
      'sent' | 'cancelled',
      { original: string; rewritten: string; change?: PlanChange }
    >
)

export type Message = {
  id: string
  from: 'person' | 'assistant'
  createdAt: string
  choiceOf?: string
  failure?: string // por que não foi enviada
  screen?: string // a tela de onde a pessoa falou
} & Reply

// `nextCursor`: há mensagens mais antigas antes dele.
export type Conversation = { messages: Message[]; nextCursor?: string | null }

type Sent = Pick<Message, 'id' | 'text' | 'choiceOf' | 'screen'>

const MAX_QUESTION_LENGTH = 2000

const base = (patientId: string) => `/patients/${patientId}`
const messagePath = (patientId: string, messageId: string) =>
  `${base(patientId)}/assistant/messages/${messageId}`

export const getConversation = (patientId: string, before?: string) =>
  api<Conversation>(
    `${base(patientId)}/assistant/messages${before ? `?before=${encodeURIComponent(before)}` : ''}`,
  )

export const sendMessage = (
  patientId: string,
  { id, text, choiceOf, screen }: Sent,
) =>
  api<Message>(`${base(patientId)}/assistant/messages`, {
    method: 'POST',
    body: { id, text, choiceOf, screen },
  })

// Sem internet a mensagem fica no aparelho, à espera de a pessoa confirmar.
export const keepMessage = (
  patientId: string,
  { id, text, choiceOf, screen, createdAt }: Message,
) =>
  putItem({
    id,
    patientId,
    kind: 'assistant_message',
    title: text,
    payload: { id, text, choiceOf, screen },
    occurredAt: createdAt,
    createdAt,
    status: 'awaitingConfirmation',
  })

export const keptMessage = ({ payload, createdAt }: OutboxItem): Message => ({
  ...(payload as Sent),
  from: 'person',
  createdAt,
})

const answerCard = (
  patientId: string,
  messageId: string,
  answer: 'confirm' | 'cancel' | 'undo',
) =>
  api<Message>(`${messagePath(patientId, messageId)}/${answer}`, {
    method: 'POST',
  })

export const confirmChange = (patientId: string, messageId: string) =>
  answerCard(patientId, messageId, 'confirm')

export const cancelChange = (patientId: string, messageId: string) =>
  answerCard(patientId, messageId, 'cancel')

export const undoSaved = (patientId: string, messageId: string) =>
  answerCard(patientId, messageId, 'undo')

// O id da mensagem é o da pergunta: o reenvio não manda duas.
export const suggestToResponsible = (
  patientId: string,
  messageId: string,
  question: string,
) =>
  api(`${base(patientId)}/questions`, {
    method: 'POST',
    body: { id: messageId, text: question.slice(0, MAX_QUESTION_LENGTH) },
  })
