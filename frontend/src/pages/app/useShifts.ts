import { useCallback, useEffect, useState } from 'react'
import {
  type ActiveShift as OngoingShift,
  getActiveShift,
  startShift,
} from '../../api/schedule.ts'
import { getPatientList } from '../../api/care.ts'
import { hasCode } from '../../api/http.ts'
import { useAction } from '../../hooks/useAction.ts'
import { isOnline } from '../../offline/network.ts'
import { useSyncChange } from '../../offline/useOffline.ts'
import { formatClock } from '../../utils/date.ts'

// Um turno por vez, para qualquer papel (contrato, seção 5). `shift` é o turno
// do paciente atual.
export function useShifts(
  patientId: string,
  onStarted: (patientId: string) => void,
) {
  const [current, setCurrent] = useState<OngoingShift | null>(null)

  // Sem resposta, fica o que já se sabia.
  const refreshShift = useCallback(
    () => void getActiveShift().then(setCurrent, () => {}),
    [],
  )
  useEffect(() => {
    if (patientId) refreshShift()
  }, [refreshShift, patientId])
  useSyncChange(refreshShift) // o envio aceito ou recusado muda o turno

  const start = useAction(async (id: string) => {
    // Sem rede, o servidor não está aqui para recusar o segundo turno.
    if (current && !isOnline()) {
      throw new Error('Encerre antes o turno que está em andamento.')
    }
    try {
      setCurrent(await startShift(id))
      onStarted(id)
    } catch (error) {
      if (hasCode(error, 'shift_already_active')) refreshShift()
      throw error
    }
  })

  function startShiftFor(id: string) {
    if (current?.patientId === id) return onStarted(id)
    start.run(id) // com turno em outro paciente, o servidor recusa e diz por quê
  }

  const activeShift = current && {
    id: current.id,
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
    refreshShift,
  }
}
