import { useState } from 'react'

// O valor de agora ou, depois que ele some, o último: o painel que fecha mantém
// o conteúdo durante a animação de saída.
export function useLastValue<T>(value: T | null) {
  const [last, setLast] = useState(value)
  if (value && value !== last) setLast(value)
  return value ?? last
}
