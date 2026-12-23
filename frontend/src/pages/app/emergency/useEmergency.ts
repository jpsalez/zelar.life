import { useEffect, useState } from 'react'
import {
  closeEmergency,
  type Emergency,
  type EmergencyOutcome,
  type EmergencyResponder,
  getActiveEmergency,
  respondToEmergency,
  triggerEmergency,
} from '../../../api/emergency.ts'
import { useAction } from '../../../hooks/useAction.ts'

const ENDED_MS = 5000
const ENDED_LABELS: Record<EmergencyOutcome, string> = {
  resolved: 'Emergência encerrada',
  mistake: 'Foi engano',
}

// A emergência do paciente atual: confirmar, tela cheia e faixa.
export function useEmergency(patientId: string) {
  const [stored, setStored] = useState<Emergency | null>(null)
  const [confirming, setConfirming] = useState(false)
  const [reopened, setReopened] = useState(false)
  // A emergência que a pessoa minimizou, mesmo sem ninguém ter respondido.
  const [collapsedId, setCollapsedId] = useState<string | null>(null)
  const [ended, setEnded] = useState<EmergencyOutcome | null>(null)
  const emergency = stored?.patientId === patientId ? stored : null

  useEffect(() => {
    getActiveEmergency(patientId).then(setStored)
  }, [patientId])

  useEffect(() => {
    if (!ended) return
    const timer = setTimeout(() => setEnded(null), ENDED_MS)
    return () => clearTimeout(timer)
  }, [ended])

  const trigger = useAction(async (by: string) => {
    const started = await triggerEmergency(patientId, {
      // `randomUUID` só existe em contexto seguro (não por IP na rede local).
      id: `${Date.now()}-${Math.random().toString(36).slice(2)}`,
      reason: `Botão apertado por ${by}`,
      source: 'button',
      startedAt: new Date().toISOString(),
    })
    setStored(started)
    setConfirming(false)
    setEnded(null)
  })

  const respond = useAction(async (action: EmergencyResponder['action']) => {
    if (!emergency) return
    setStored(await respondToEmergency(emergency.id, action))
    setReopened(false)
  })

  const close = useAction(async (outcome: EmergencyOutcome) => {
    if (!emergency) return
    await closeEmergency(emergency.id, outcome)
    setStored(null)
    setReopened(false)
    setEnded(outcome)
  })

  return {
    emergency,
    confirming,
    expanded:
      emergency !== null &&
      emergency.id !== collapsedId &&
      (reopened || emergency.responders.length === 0),
    endedMessage: ended && ENDED_LABELS[ended],
    trigger,
    respond,
    close,
    open: () => {
      if (!emergency) return setConfirming(true)
      setCollapsedId(null)
      setReopened(true)
    },
    cancel: () => {
      trigger.reset()
      setConfirming(false)
    },
    collapse: () => {
      setCollapsedId(emergency?.id ?? null)
      setReopened(false)
    },
  }
}

export type EmergencyState = ReturnType<typeof useEmergency>
