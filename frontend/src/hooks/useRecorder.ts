import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { getCurrentUser } from '../api/session.ts'

const MAX_SECONDS = 120
const MAX_AUDIO_BYTES = 10 * 1024 * 1024

// Quantas gravações, no app todo, ainda não foram entregues.
let busy = 0
const listeners = new Set<() => void>()

function count(change: number) {
  busy += change
  listeners.forEach((listener) => listener())
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export const useRecorderBusy = () =>
  useSyncExternalStore(subscribe, () => busy > 0)

// "1:05"
export const formatDuration = (seconds: number) =>
  `${Math.floor(seconds / 60)}:${String(Math.floor(seconds % 60)).padStart(2, '0')}`

export const MAX_DURATION = formatDuration(MAX_SECONDS)

// Grava com o microfone, por até 2 minutos, e entrega o áudio. Ao sair da tela
// a gravação é descartada, ou entregue assim mesmo com `keepOnUnmount`. Quem
// acompanha a fala com `onStream` devolve como parar de acompanhar.
export function useRecorder(
  onRecorded: (audio: Blob, seconds: number) => unknown,
  {
    keepOnUnmount = false,
    onStream,
  }: {
    keepOnUnmount?: boolean
    onStream?: (stream: MediaStream) => () => void
  } = {},
) {
  const [recording, setRecording] = useState(false)
  const [seconds, setSeconds] = useState(0)
  const [error, setError] = useState('')
  const recorder = useRef<MediaRecorder | null>(null)
  const starting = useRef<Promise<void> | null>(null)
  const gone = useRef(false)
  const discarded = useRef(false)

  useEffect(() => {
    if (!recording) return
    const startedAt = Date.now()
    const timer = setInterval(() => {
      const elapsed = Math.floor((Date.now() - startedAt) / 1000)
      setSeconds(Math.min(elapsed, MAX_SECONDS))
      if (elapsed >= MAX_SECONDS) recorder.current?.stop()
    }, 250)
    return () => clearInterval(timer)
  }, [recording])

  useEffect(() => {
    gone.current = false
    return () => {
      gone.current = true
      recorder.current?.stop()
    }
  }, [])

  async function record() {
    setError('')
    // O áudio é da conta que começou a gravar: saindo dela, some.
    const owner = getCurrentUser()?.id
    let stream: MediaStream
    try {
      stream = await navigator.mediaDevices.getUserMedia({ audio: true })
    } catch {
      if (discarded.current) return
      setError('Sem acesso ao microfone. Escreva no campo.')
      return
    }
    const release = () => stream.getTracks().forEach((track) => track.stop())
    // Saiu da tela ou cancelou enquanto o microfone abria.
    if (gone.current || discarded.current) return release()
    // O que estiver tocando entraria na gravação.
    document.querySelectorAll('audio').forEach((audio) => audio.pause())

    const chunks: Blob[] = []
    const session = new MediaRecorder(stream)
    const startedAt = Date.now()
    const unfollow = onStream?.(stream)
    session.ondataavailable = (event) => chunks.push(event.data)
    session.onstop = async () => {
      unfollow?.()
      release()
      setRecording(false)
      const audio = new Blob(chunks, { type: session.mimeType })
      const length = Math.round((Date.now() - startedAt) / 1000)
      const lost =
        (gone.current && !keepOnUnmount) || getCurrentUser()?.id !== owner
      if (discarded.current || lost) return count(-1)
      if (audio.size > MAX_AUDIO_BYTES) {
        setError('A gravação ficou grande demais. Grave um trecho menor.')
      } else {
        await onRecorded(audio, Math.min(Math.max(length, 1), MAX_SECONDS))
      }
      count(-1)
    }
    recorder.current = session
    session.start()
    count(1)
    setSeconds(0)
    setRecording(true)
  }

  // Dois toques seguidos não abrem duas gravações. Cancelar e pedir de novo
  // antes de o microfone abrir volta a valer a que está abrindo.
  function start() {
    if (recorder.current?.state === 'recording') return Promise.resolve()
    discarded.current = false
    starting.current ??= record().finally(() => {
      starting.current = null
    })
    return starting.current
  }

  return {
    recording,
    seconds,
    error,
    start,
    stop: () => recorder.current?.stop(),
    // Para sem entregar o áudio.
    cancel: () => {
      discarded.current = true
      recorder.current?.stop()
    },
  }
}
