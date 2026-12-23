import { useEffect, useState } from 'react'
import { type Caregiver, getCaregivers } from '../../../api/schedule.ts'

type Loaded = { patientId: string; caregivers: Caregiver[] }

// Quem pode ser escolhido num turno. Só o responsável escolhe.
export function useCaregivers(patientId: string, enabled: boolean) {
  const [loaded, setLoaded] = useState<Loaded | null>(null)

  useEffect(() => {
    if (!enabled) return
    let ignore = false
    getCaregivers(patientId).then(
      (caregivers) => !ignore && setLoaded({ patientId, caregivers }),
      () => !ignore && setLoaded({ patientId, caregivers: [] }),
    )
    return () => {
      ignore = true
    }
  }, [patientId, enabled])

  return loaded?.patientId === patientId ? loaded.caregivers : []
}
