import { useCallback, useState } from 'react'

// O paciente escolhido fica no aparelho, um por conta. Quem perdeu o acesso a
// ele cai no primeiro da lista.
export function useChosenPatient(userId?: string) {
  const key = `zelar-patient:${userId}`
  const [chosen, setChosen] = useState(() => localStorage.getItem(key) ?? '')
  const choose = useCallback(
    (id: string) => {
      localStorage.setItem(key, id)
      setChosen(id)
    },
    [key],
  )
  return [chosen, choose] as const
}
