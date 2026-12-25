import { useCallback, useEffect, useState } from 'react'
import {
  type ActiveShift as OngoingShift,
  getActiveShift,
  startShift,
} from '../../api/schedule.ts'
import { getPatientList, loadPatients } from '../../api/care.ts'
import { hasCode } from '../../api/http.ts'
import { useAction } from '../../hooks/useAction.ts'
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

  const start = useAction(async (id: string) => {
    try {
      setCurrent(await startShift(id))
      void loadPatients() // `hadShift` passa a valer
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
