import { useState } from 'react'
import { formatClock } from '../../utils/date.ts'
import type { Shift } from './useAppContext.ts'

// O turno de cada paciente, em memória (a passagem de turno, seção 6.6, ainda
// não existe).
export function useShifts(patientId: string) {
  const [shifts, setShifts] = useState<Record<string, Shift | null>>({})
  const setShift = (shift: Shift | null) =>
    setShifts((current) => ({ ...current, [patientId]: shift }))

  return {
    shift: shifts[patientId] ?? null,
    startShift: () => setShift({ startedAt: formatClock(new Date()) }),
    endShift: () => setShift(null),
  }
}
