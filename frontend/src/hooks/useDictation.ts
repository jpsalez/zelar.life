import { useEffect, useRef, useState } from 'react'
import { errorMessage } from '../api/http.ts'
import { transcribeAudio } from '../api/transcription.ts'

export type DictationState = 'idle' | 'recording' | 'transcribing'

const MAX_SECONDS = 120
const MAX_AUDIO_BYTES = 10 * 1024 * 1024

// Grava com o microfone, transcreve e entrega o texto para a pessoa revisar.
// O áudio fica só na memória, até a transcrição.
export function useDictation(
  patientId: string,
  onText: (text: string) => void,
) {
  const [state, setState] = useState<DictationState>('idle')
  const [seconds, setSeconds] = useState(0)
  const [error, setError] = useState('')
  const recorder = useRef<MediaRecorder | null>(null)

  useEffect(() => {
    if (state !== 'recording') return
    const timer = setInterval(() => setSeconds((value) => value + 1), 1000)
    return () => clearInterval(timer)
  }, [state])

  useEffect(() => {
    if (seconds >= MAX_SECONDS && recorder.current?.state === 'recording') {
      recorder.current.stop()
    }
  }, [seconds])

  useEffect(
    () => () => {
      if (!recorder.current) return
      recorder.current.onstop = null
      recorder.current.stream.getTracks().forEach((track) => track.stop())
    },
    [],
  )

  async function transcribe(audio: Blob) {
    if (audio.size > MAX_AUDIO_BYTES) {
      throw new Error('A gravação ficou grande demais. Grave um trecho menor.')
    }
    onText(await transcribeAudio(patientId, audio))
  }

  async function start() {
    setError('')
    let stream: MediaStream
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: true })
    } catch {
      setError('Sem acesso ao microfone. Escreva no campo.')
      return
    }

    const chunks: Blob[] = []
    const session = new MediaRecorder(stream)
    session.ondataavailable = (event) => chunks.push(event.data)
    session.onstop = async () => {
      stream.getTracks().forEach((track) => track.stop())
      setState('transcribing')
      try {
        await transcribe(new Blob(chunks, { type: session.mimeType }))
      } catch (caught) {
        setError(errorMessage(caught))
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
