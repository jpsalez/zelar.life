import { useState } from 'react'
import { signOut } from '../../../api/auth.ts'
import { useOutbox } from '../../../offline/useOffline.ts'

// Sair apaga o que não foi enviado: havendo fila, pergunta antes (spec 15).
// `confirm` são as props de `SignOutConfirm`.
export function useSignOut(onLeft: () => void = () => {}) {
  const unsent = useOutbox().items.length
  const [asking, setAsking] = useState(false)

  async function leave() {
    await signOut()
    onLeft()
  }

  return {
    request: () => (unsent > 0 ? setAsking(true) : void leave()),
    confirm: {
      unsent: asking ? unsent : 0,
      onStay: () => setAsking(false),
      onLeave: leave,
    },
  }
}
