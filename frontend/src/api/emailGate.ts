import { onUserChange } from './session.ts'

// O servidor recusou a conta por faltar confirmar o e-mail: o app mostra só o
// pedido de confirmação até a pessoa confirmar ou sair.
let held = false
const listeners = new Set<() => void>()

export const isEmailHeld = () => held

export function subscribeEmailHeld(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function setEmailHeld(next: boolean) {
  if (next === held) return
  held = next
  listeners.forEach((listener) => listener())
}

// Outra conta, ou ninguém: a espera era da anterior.
onUserChange(() => setEmailHeld(false))
