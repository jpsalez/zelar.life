import { useCallback, useSyncExternalStore } from 'react'
import { addDays, atClock, todayISO } from '../utils/date.ts'

// O hoje no fuso do paciente, que vira sozinho à meia-noite. `zone` é o mesmo
// fuso dado a `setTimeZone`, usado por `atClock`.
export function useToday(zone?: string) {
  const subscribe = useCallback(
    (check: () => void) => {
      let timer: ReturnType<typeof setTimeout>
      function arm() {
        clearTimeout(timer)
        const midnight = atClock('00:00', addDays(todayISO(zone), 1))
        timer = setTimeout(
          wake,
          Math.max(1000, midnight.getTime() - Date.now()),
        )
      }
      // O aparelho suspenso não roda o relógio: confere também ao voltar.
      function wake() {
        check()
        arm()
      }
      arm()
      document.addEventListener('visibilitychange', wake)
      return () => {
        clearTimeout(timer)
        document.removeEventListener('visibilitychange', wake)
      }
    },
    [zone],
  )
  return useSyncExternalStore(subscribe, () => todayISO(zone))
}
