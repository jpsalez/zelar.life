import { useCallback, useEffect, useRef, useState } from 'react'
import {
  closeEmergency,
  type Emergency,
  emergencyIntent,
  type EmergencyOutcome,
  type EmergencyResponder,
  getActiveEmergency,
  respondToEmergency,
  triggerEmergency,
} from '../../../api/emergency.ts'
import {
  isConnected,
  subscribeConnection,
  subscribeEvents,
} from '../../../api/events.ts'
import { hasCode } from '../../../api/http.ts'
import { forgetIntent } from '../../../api/intent.ts'
import { useAction } from '../../../hooks/useAction.ts'
import { useSyncChange } from '../../../offline/useOffline.ts'

const ENDED_MS = 5000
const POLL_MS = 5000
// O que identifica um toque do alarme: outro toque traz a tela de volta.
const ringOf = ({ id, rangAt }: Emergency) => `${id}|${rangAt}`

// Alguém já respondeu a este toque?
const answered = ({ rangAt, responders }: Emergency) =>
  responders.some(({ at }) => Date.parse(at) >= Date.parse(rangAt))

const ENDED_LABELS: Record<EmergencyOutcome, string> = {
  resolved: 'Emergência encerrada',
  mistake: 'Foi engano',
}

// A emergência do paciente atual: confirmar, tela cheia e faixa.
export function useEmergency(patientId: string) {
  const [stored, setStored] = useState<Emergency | null>(null)
  const [confirming, setConfirming] = useState(false)
  const [reopened, setReopened] = useState(false)
  // O toque que a pessoa minimizou, mesmo sem ninguém ter respondido.
  const [collapsedRing, setCollapsedRing] = useState<string | null>(null)
  const [ended, setEnded] = useState<EmergencyOutcome | null>(null)
  const emergency = stored?.patientId === patientId ? stored : null
  // Cresce a cada busca e a cada ação: só a resposta mais nova entra.
  const generation = useRef(0)

  const put = useCallback((next: Emergency | null) => {
    generation.current += 1
    setStored(next)
  }, [])

  // Sem resposta, fica o que já se sabia (`undefined`).
  const refresh = useCallback(async () => {
    if (!patientId) return undefined
    const asked = ++generation.current
    try {
      const next = await getActiveEmergency(patientId)
      if (asked === generation.current) setStored(next)
      return next
    } catch {
      return undefined
    }
  }, [patientId])

  // Busca a cada evento. Sem a conexão de pé, ou se a busca falhar, pergunta de
  // novo a cada 5 s: a emergência não pode ficar muda. Parada com a aba oculta.
  useEffect(() => {
    let run = 0
    let timer: ReturnType<typeof setTimeout>
    async function poll(own: number) {
      const asked = generation.current + 1
      const found = await refresh()
      // Outra resposta passou na frente desta: a mudança pode não ter entrado.
      const overtaken = generation.current !== asked
      const again = overtaken || found === undefined || !isConnected()
      if (own === run && again) timer = setTimeout(poll, POLL_MS, own)
    }
    function restart() {
      run += 1
      clearTimeout(timer)
      if (!document.hidden) void poll(run)
    }
    restart()
    document.addEventListener('visibilitychange', restart)
    const unsubscribeEvents = subscribeEvents('emergency', restart, patientId)
    const unsubscribeConnection = subscribeConnection(() => {
      if (!isConnected()) restart()
    })
    return () => {
      run += 1
      clearTimeout(timer)
      document.removeEventListener('visibilitychange', restart)
      unsubscribeEvents()
      unsubscribeConnection()
    }
  }, [refresh, patientId])
  // A que espera envio muda sem o servidor saber.
  useSyncChange(() => void refresh())

  // Trocar de paciente abandona o toque que não chegou a ser confirmado.
  useEffect(() => () => forgetIntent(emergencyIntent(patientId)), [patientId])

  useEffect(() => {
    if (!ended) return
    const timer = setTimeout(() => setEnded(null), ENDED_MS)
    return () => clearTimeout(timer)
  }, [ended])

  async function raise(
    draft: Pick<Emergency, 'reason' | 'source'>,
    messageId?: string,
  ) {
    put(await triggerEmergency(patientId, draft, messageId))
    setCollapsedRing(null)
    setConfirming(false)
    setEnded(null)
  }

  const trigger = useAction((by: string) =>
    raise({ reason: `Botão apertado por ${by}`, source: 'button' }),
  )

  // Outra pessoa encerrou antes: a tela se acerta.
  async function answer<T>(request: Promise<T>) {
    try {
      return await request
    } catch (error) {
      if (hasCode(error, 'emergency_closed')) void refresh()
      throw error
    }
  }

  const respond = useAction(async (action: EmergencyResponder['action']) => {
    if (!emergency) return
    put(await answer(respondToEmergency(emergency, action)))
    setReopened(false)
  })

  const close = useAction(async (outcome: EmergencyOutcome) => {
    if (!emergency) return
    await answer(closeEmergency(emergency, outcome))
    put(null)
    setReopened(false)
    setEnded(outcome)
  })

  // O botão de emergência: mostra a que está aberta ou pede a confirmação.
  async function open() {
    if (!emergency) return setConfirming(true)
    setCollapsedRing(null)
    setReopened(true)
    // Já tinha sido encerrada e a tela ainda não sabia: dá para avisar de novo.
    if ((await refresh()) === null) setConfirming(true)
  }

  return {
    emergency,
    confirming,
    expanded:
      emergency !== null &&
      ringOf(emergency) !== collapsedRing &&
      (reopened || !answered(emergency)),
    endedMessage: ended && ENDED_LABELS[ended],
    trigger,
    raise,
    refresh,
    respond,
    close,
    open,
    cancel: () => {
      forgetIntent(emergencyIntent(patientId))
      trigger.reset()
      setConfirming(false)
    },
    collapse: () => {
      setCollapsedRing(emergency && ringOf(emergency))
      setReopened(false)
    },
  }
}

export type EmergencyState = ReturnType<typeof useEmergency>
