import { useCallback, useEffect, useState } from 'react'
import {
  type ActiveShift as OngoingShift,
  endShift,
  getActiveShift,
  startShift,
} from '../../api/schedule.ts'
import { getPatientList } from '../../api/care.ts'
import { hasCode } from '../../api/http.ts'
import { useAction } from '../../hooks/useAction.ts'
import { formatClock } from '../../utils/date.ts'

// Um turno por vez, para qualquer papel (contrato, seção 5). `shift` é o turno
// do paciente atual.
export function useShifts(patientId: string) {
  const [current, setCurrent] = useState<OngoingShift | null>(null)
  const [confirmingEnd, setConfirmingEnd] = useState(false)

  // Sem resposta, fica o que já se sabia.
  const refreshShift = useCallback(
    () => void getActiveShift().then(setCurrent, () => {}),
    [],
  )
  useEffect(() => {
    if (patientId) refreshShift()
  }, [refreshShift, patientId])

  const start = useAction(async (id: string) => {
    try {
      setCurrent(await startShift(id))
    } catch (error) {
      if (hasCode(error, 'shift_already_active')) refreshShift()
      throw error
    }
  })

  const end = useAction(async () => {
    if (!current) return
    try {
      await endShift(current.patientId, current.id)
    } catch (error) {
      // Já foi encerrado em outro lugar.
      if (!hasCode(error, 'shift_not_active')) throw error
    }
    setCurrent(null)
    setConfirmingEnd(false)
  })

  function startShiftFor(id: string) {
    if (!current) start.run(id) // nunca troca de turno sem aviso
  }

  const activeShift = current && {
    patientId: current.patientId,
    // O turno pode ser de outro paciente, em outro fuso.
    startedAt: formatClock(
      new Date(current.startedAt),
      getPatientList().patients?.find(({ id }) => id === current.patientId)
        ?.timeZone,
    ),
  }
  const here = activeShift?.patientId === patientId

  return {
    activeShift,
    shift: here ? activeShift : null,
    elsewherePatientId: here ? null : (activeShift?.patientId ?? null),
    startShift: () => startShiftFor(patientId),
    startShiftFor,
    startError: start.error,
    confirmingEnd,
    requestEndShift: () => setConfirmingEnd(true),
    cancelEndShift: () => {
      end.reset()
      setConfirmingEnd(false)
    },
    endShift: end.run,
    ending: end.pending,
    endError: end.error,
    refreshShift,
  }
}
