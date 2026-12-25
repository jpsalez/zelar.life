import { useEffect, useState } from 'react'
import { getVitalsRanges, type VitalsRange } from '../../../api/records.ts'

export function useVitalsRanges(patientId: string, enabled: boolean) {
  const [ranges, setRanges] = useState<Record<string, VitalsRange>>({})

  useEffect(() => {
    // Sem as faixas o formulário segue, só sem o aviso.
    if (enabled) getVitalsRanges(patientId).then(setRanges, () => {})
  }, [patientId, enabled])

  return ranges
}
