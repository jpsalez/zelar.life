import { useState } from 'react'

const CONNECTION_ERROR =
  'Não foi possível concluir. Verifique a conexão e tente de novo.'

// Uma ação (de botão ou de formulário) com o erro e o "enviando".
export function useAction<Args extends unknown[]>(
  action: (...args: Args) => Promise<void>,
) {
  const [error, setError] = useState('')
  const [pending, setPending] = useState(false)

  async function run(...args: Args) {
    setError('')
    setPending(true)
    try {
      await action(...args)
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : CONNECTION_ERROR)
    } finally {
      setPending(false)
    }
  }

  return { run, error, pending, reset: () => setError('') }
}
