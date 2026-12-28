import { useEffect, useRef, useState } from 'react'
import { errorMessage } from '../api/http.ts'
import { transcribeAudio } from '../api/transcription.ts'
import { followSpeech, type Speech } from './followSpeech.ts'
import { useRecorder } from './useRecorder.ts'

export type DictationState = 'idle' | 'recording' | 'transcribing'

// Grava, transcreve e entrega o texto, menos a quem já saiu da tela. O áudio fica
// só na memória, até a transcrição. `heard` é o já entendido durante a fala.
export function useDictation(
  patientId: string,
  onText: (text: string) => void,
) {
  const [transcribing, setTranscribing] = useState(false)
  const [failure, setFailure] = useState('')
  const [heard, setHeard] = useState('')
  const speech = useRef<Speech | null>(null)
  const gone = useRef(false)
  useEffect(() => {
    gone.current = false
    return () => {
      gone.current = true
    }
  }, [])
  const transcribe = (audio: Blob, seconds: number) =>
    transcribeAudio(patientId, audio, seconds)

  function follow(stream: MediaStream) {
    const current = followSpeech(stream, transcribe, (text) => {
      if (speech.current === current) setHeard(text)
    })
    speech.current = current
    return current.stop
  }

  const recorder = useRecorder(
    async (audio, seconds) => {
      setTranscribing(true)
      try {
        const text =
          (await speech.current?.finish()) || (await transcribe(audio, seconds))
        if (!gone.current) onText(text)
      } catch (caught) {
        setFailure(`Não consegui transcrever. ${errorMessage(caught)}`)
      }
      setTranscribing(false)
    },
    { onStream: follow },
  )
  const state: DictationState = recorder.recording
    ? 'recording'
    : transcribing
      ? 'transcribing'
      : 'idle'

  function start() {
    setFailure('')
    setHeard('')
    speech.current = null
    return recorder.start()
  }

  return {
    state,
    heard,
    seconds: recorder.seconds,
    error: recorder.error || failure,
    start,
    stop: recorder.stop,
    cancel: recorder.cancel,
  }
}
