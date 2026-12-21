import { useOutletContext } from 'react-router'
import type { User } from '../../api/auth.ts'
import type { Patient, Summary } from '../../api/care.ts'

export type AppContext = { user: User; patient: Patient; summary: Summary }

export function useAppContext() {
  return useOutletContext<AppContext>()
}
