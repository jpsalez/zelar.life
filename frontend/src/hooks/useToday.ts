import { useSyncExternalStore } from 'react'
import { todayISO } from '../utils/date.ts'

const CHECK_MS = 30_000

// O aparelho suspenso não roda o relógio: confere também ao voltar.
function subscribe(check: () => void) {
  const timer = setInterval(check, CHECK_MS)
  document.addEventListener('visibilitychange', check)
  return () => {
    clearInterval(timer)
    document.removeEventListener('visibilitychange', check)
  }
}

// O hoje no fuso do paciente, que vira sozinho à meia-noite.
export const useToday = (zone?: string) =>
  useSyncExternalStore(subscribe, () => todayISO(zone))
