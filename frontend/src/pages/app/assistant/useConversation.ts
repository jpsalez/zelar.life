import { useCallback } from 'react'
import {
  keepMessage,
  keptMessage,
  type Message,
  sendMessage,
} from '../../../api/assistant.ts'
import { NetworkError } from '../../../api/errors.ts'
import { errorMessage } from '../../../api/http.ts'
import { isEmergencyText } from '../../../offline/emergencyTerms.ts'
import { dropItems, type OutboxItem } from '../../../offline/outbox.ts'
import { useOutbox } from '../../../offline/useOffline.ts'
import { newId } from '../../../utils/id.ts'
import type { TalkScreen } from '../navigation.ts'
import { assistantAlarm } from '../records/assistantAlarm.ts'
import { useAppContext } from '../useAppContext.ts'
import { updateConversation, useStoredConversation } from './conversations.ts'

// Enviar, falhar, guardar sem internet, desfazer e escolher: o mesmo na tela do
// Assistente e no painel de falar.
export function useConversation(screen?: TalkScreen) {
  const { patient, checkEmergency, raiseEmergency, refreshSummary } =
    useAppContext()
  const waiting = useOutbox().items.filter(
    ({ kind, patientId }) =>
      kind === 'assistant_message' && patientId === patient.id,
  )
  const { messages, sending } = useStoredConversation(patient.id)

  const setMessages = useCallback(
    (change: (list: Message[]) => Message[]) =>
      updateConversation(patient.id, ({ messages }) => ({
        messages: change(messages),
      })),
    [patient.id],
  )

  const append = (message: Message) => setMessages((list) => [...list, message])

  const track = (id: string) =>
    updateConversation(patient.id, ({ sending }) => ({
      sending: [...sending, id],
    }))

  const settle = (id: string) =>
    updateConversation(patient.id, ({ sending }) => ({
      sending: sending.filter((other) => other !== id),
    }))

  const update = (id: string, change: (message: Message) => Message) =>
    setMessages((list) =>
      list.map((message) => (message.id === id ? change(message) : message)),
    )

  // `resolved` depende do tipo do cartão, que quem chama conhece.
  const patch = (
    id: string,
    changes: { failure?: string; resolved?: string },
  ) => update(id, (message) => ({ ...message, ...changes }) as Message)

  // Confirmar e desfazer mudam o que as telas mostram.
  function replace(next: Message) {
    update(next.id, () => next)
    refreshSummary()
  }

  // Sem internet a mensagem fica guardada e não é executada sozinha; os termos
  // graves valem no aparelho, com o id da mensagem (spec 15).
  async function hold(message: Message) {
    if (isEmergencyText(message.text)) {
      raiseEmergency(
        { reason: 'Aviso pelo assistente', source: 'assistant' },
        message.id,
      )
    }
    await keepMessage(patient.id, message)
    setMessages((list) => list.filter(({ id }) => id !== message.id))
  }

  function show(reply: Message) {
    append(reply)
    if (reply.emergency) checkEmergency()
    if (!reply.saved) return
    refreshSummary()
    if (reply.emergency || !reply.saved.some(({ kind }) => kind === 'record')) {
      return
    }
    void assistantAlarm(patient.id, reply.createdAt).then(
      (reason) => {
        if (reason) raiseEmergency({ reason, source: 'vitals' })
      },
      // Sem os valores não há o que conferir.
      () => {},
    )
  }

  async function ask(message: Message) {
    track(message.id)
    try {
      show(await sendMessage(patient.id, message))
    } catch (error) {
      const held =
        error instanceof NetworkError &&
        (await hold(message).then(
          () => true,
          () => false,
        ))
      if (held) return
      patch(message.id, { failure: errorMessage(error) })
      // Uma mensagem de emergência dispara mesmo sem resposta.
      checkEmergency()
    } finally {
      settle(message.id)
    }
  }

  function send(text: string, choiceOf?: string) {
    const message: Message = {
      id: newId(),
      from: 'person',
      createdAt: new Date().toISOString(),
      text,
      choiceOf,
      screen,
    }
    append(message)
    return ask(message)
  }

  // A guardada só sai do aparelho depois de enviada; sem rede, segue guardada.
  async function sendKept(item: OutboxItem) {
    const message = keptMessage(item)
    track(message.id)
    try {
      const reply = await sendMessage(patient.id, message)
      await dropItems([item])
      append(message)
      show(reply)
    } catch (error) {
      if (error instanceof NetworkError) return
      await dropItems([item])
      append({ ...message, failure: errorMessage(error) })
    } finally {
      settle(message.id)
    }
  }

  function retry(message: Message) {
    patch(message.id, { failure: undefined })
    ask(message)
  }

  function choose(message: Message, option: string) {
    patch(message.id, { resolved: option })
    send(option, message.id)
  }

  return {
    messages,
    setMessages,
    sending,
    thinking: sending.length > 0,
    waiting,
    send,
    sendKept,
    retry,
    patch,
    replace,
    choose,
  }
}
