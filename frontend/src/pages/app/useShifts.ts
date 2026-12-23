import { useState } from 'react'
import { formatClock } from '../../utils/date.ts'
import type { ActiveShift } from './useAppContext.ts'

// Um turno por vez, para qualquer papel (contrato, seção 5), em memória.
// `shift` é o turno do paciente atual.
export function useShifts(patientId: string) {
  const [activeShift, setActiveShift] = useState<ActiveShift | null>(null)
  const [confirmingEnd, setConfirmingEnd] = useState(false)

  function startShiftFor(id: string) {
    if (activeShift) return // nunca troca de turno sem aviso
    setActiveShift({ patientId: id, startedAt: formatClock(new Date()) })
  }

  const here = activeShift?.patientId === patientId

  return {
    activeShift,
    shift: here ? activeShift : null,
    elsewherePatientId: here ? null : (activeShift?.patientId ?? null),
    startShift: () => startShiftFor(patientId),
    startShiftFor,
    confirmingEnd,
    requestEndShift: () => setConfirmingEnd(true),
    cancelEndShift: () => setConfirmingEnd(false),
    endShift: () => {
      setActiveShift(null)
      setConfirmingEnd(false)
    },
  }
}
