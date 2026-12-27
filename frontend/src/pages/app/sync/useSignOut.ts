import { useState } from 'react'
import { signOut } from '../../../api/auth.ts'
import { useOutbox } from '../../../offline/useOffline.ts'

// Sair apaga o que não foi enviado: havendo fila, pergunta antes (spec 15).
// `confirm` são as props de `SignOutConfirm`.
export function useSignOut(onLeft: () => void = () => {}) {
  const { items } = useOutbox()
  const [asking, setAsking] = useState(false)

  async function leave() {
    await signOut()
    onLeft()
  }

  return {
    request: () => (items.length > 0 ? setAsking(true) : void leave()),
    confirm: {
      open: asking && items.length > 0,
      unsent: items,
      onStay: () => setAsking(false),
      onLeave: leave,
    },
  }
}
