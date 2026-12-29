import { useEffect, useEffectEvent } from 'react'
import { subscribeEvents, type Topic } from '../api/events.ts'

// Busca de novo quando o servidor diz que o assunto mudou.
export function useServerEvent(
  topic: Topic,
  onEvent: () => void,
  patientId?: string,
) {
  const changed = useEffectEvent(onEvent)
  useEffect(
    () => subscribeEvents(topic, () => changed(), patientId),
    [topic, patientId],
  )
}
