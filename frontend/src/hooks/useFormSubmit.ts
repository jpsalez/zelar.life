import { useState, type FormEvent } from 'react'

const CONNECTION_ERROR =
  'Não foi possível concluir. Verifique a conexão e tente de novo.'

export function useFormSubmit(action: (form: FormData) => Promise<void>) {
  const [error, setError] = useState('')
  const [pending, setPending] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setError('')
    setPending(true)
    try {
      await action(new FormData(event.currentTarget))
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : CONNECTION_ERROR)
    } finally {
      setPending(false)
    }
  }

  return { handleSubmit, error, pending }
}
