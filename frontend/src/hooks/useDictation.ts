import { useEffect, useRef, useState } from 'react'
import { transcribeAudio } from '../api/transcription.ts'

export type DictationState = 'idle' | 'recording' | 'transcribing'
export type DictationError = 'denied' | 'failed' | null

// Grava com o microfone, transcreve e entrega o texto para a pessoa revisar.
// O áudio fica só na memória, até a transcrição.
export function useDictation(onText: (text: string) => void) {
  const [state, setState] = useState<DictationState>('idle')
  const [seconds, setSeconds] = useState(0)
  const [error, setError] = useState<DictationError>(null)
  const recorder = useRef<MediaRecorder | null>(null)

  useEffect(() => {
    if (state !== 'recording') return
    const timer = setInterval(() => setSeconds((value) => value + 1), 1000)
    return () => clearInterval(timer)
  }, [state])

  useEffect(
    () => () => {
      if (!recorder.current) return
      recorder.current.onstop = null
      recorder.current.stop()
      recorder.current.stream.getTracks().forEach((track) => track.stop())
    },
    [],
  )

  async function start() {
    setError(null)
    let stream: MediaStream
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: true })
    } catch {
      setError('denied')
      return
    }

    const chunks: Blob[] = []
    const session = new MediaRecorder(stream)
    session.ondataavailable = (event) => chunks.push(event.data)
    session.onstop = async () => {
      stream.getTracks().forEach((track) => track.stop())
      setState('transcribing')
      try {
        onText(
          await transcribeAudio(new Blob(chunks, { type: session.mimeType })),
        )
      } catch {
        setError('failed')
      }
      setState('idle')
    }
    recorder.current = session
    session.start()
    setSeconds(0)
    setState('recording')
  }

  return { state, seconds, error, start, stop: () => recorder.current?.stop() }
}
