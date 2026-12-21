import { useEffect, useRef, useState } from 'react'

// O TypeScript ainda não traz o construtor da Web Speech API.
type Recognition = {
  lang: string
  continuous: boolean
  start(): void
  stop(): void
  onresult: ((event: SpeechRecognitionEvent) => void) | null
  onerror: ((event: { error: string }) => void) | null
  onend: (() => void) | null
}

declare global {
  interface Window {
    SpeechRecognition?: new () => Recognition
    webkitSpeechRecognition?: new () => Recognition
  }
}

// Tocar para começar e tocar para parar; cada trecho reconhecido vai para
// `onText`, para a pessoa revisar antes de enviar.
export function useSpeechRecognition(onText: (text: string) => void) {
  const [listening, setListening] = useState(false)
  const [seconds, setSeconds] = useState(0)
  const [error, setError] = useState('')
  const recognition = useRef<Recognition | null>(null)

  useEffect(() => {
    if (!listening) return
    const timer = setInterval(() => setSeconds((value) => value + 1), 1000)
    return () => clearInterval(timer)
  }, [listening])

  useEffect(() => () => recognition.current?.stop(), [])

  function toggle() {
    if (recognition.current) {
      recognition.current.stop()
      return
    }
    const Speech = window.SpeechRecognition ?? window.webkitSpeechRecognition
    if (!Speech) {
      setError('Este navegador não permite ditar. Escreva a mensagem.')
      return
    }

    const session = new Speech()
    session.lang = 'pt-BR'
    session.continuous = true
    session.onresult = (event) =>
      onText(event.results[event.resultIndex][0].transcript.trim())
    session.onerror = (event) =>
      setError(
        event.error === 'not-allowed'
          ? 'Libere o microfone nas configurações do navegador para ditar.'
          : 'Não deu para ouvir. Tente de novo.',
      )
    session.onend = () => {
      recognition.current = null
      setListening(false)
    }

    recognition.current = session
    session.start()
    setError('')
    setSeconds(0)
    setListening(true)
  }

  return { listening, seconds, error, toggle }
}
