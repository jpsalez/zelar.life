import type { FormEvent } from 'react'
import { useAction } from './useAction.ts'

export function useFormSubmit(action: (form: FormData) => Promise<void>) {
  const { run, error, pending } = useAction(action)

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    return run(new FormData(event.currentTarget))
  }

  return { handleSubmit, error, pending }
}
