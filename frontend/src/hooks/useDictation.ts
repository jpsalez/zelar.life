import { useState } from 'react'
import { errorMessage } from '../api/http.ts'
import { transcribeAudio } from '../api/transcription.ts'
import { useRecorder } from './useRecorder.ts'

export type DictationState = 'idle' | 'recording' | 'transcribing'

// Grava, transcreve e entrega o texto para a pessoa revisar. O áudio fica só na
// memória, até a transcrição.
export function useDictation(
  patientId: string,
  onText: (text: string) => void,
) {
  const [transcribing, setTranscribing] = useState(false)
  const [failure, setFailure] = useState('')
  const recorder = useRecorder(async (audio, seconds) => {
    setTranscribing(true)
    try {
      onText(await transcribeAudio(patientId, audio, seconds))
    } catch (caught) {
      setFailure(`Não consegui transcrever. ${errorMessage(caught)}`)
    }
    setTranscribing(false)
  })
  const state: DictationState = recorder.recording
    ? 'recording'
    : transcribing
      ? 'transcribing'
      : 'idle'

  function start() {
    setFailure('')
    return recorder.start()
  }

  return {
    state,
    seconds: recorder.seconds,
    error: recorder.error || failure,
    start,
    stop: recorder.stop,
    cancel: recorder.cancel,
  }
}
