import { useEffect, useState } from 'react'
import { getVitalsRanges, type VitalsRange } from '../../../api/records.ts'

export function useVitalsRanges(patientId: string, enabled: boolean) {
  const [ranges, setRanges] = useState<Record<string, VitalsRange>>({})

  useEffect(() => {
    if (enabled) getVitalsRanges(patientId).then(setRanges)
  }, [patientId, enabled])

  return ranges
}
