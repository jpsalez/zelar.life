import { useOutletContext } from 'react-router'
import type { User } from '../../api/auth.ts'
import type { Patient, Summary } from '../../api/care.ts'

export type Shift = { startedAt: string }

export type AppContext = {
  user: User
  patient: Patient
  summary: Summary
  shift: Shift | null
  startShift: () => void
  endShift: () => void
  refreshSummary: () => void
}

export function useAppContext() {
  return useOutletContext<AppContext>()
}
