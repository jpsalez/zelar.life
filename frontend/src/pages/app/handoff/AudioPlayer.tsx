import { Pause, Play, Trash2 } from 'lucide-react'
import { type ReactNode, useEffect, useRef, useState } from 'react'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { formatDuration } from '../../../hooks/useRecorder.ts'
import { formatClock } from '../../../utils/date.ts'
import styles from './Audio.module.css'
import DeleteConfirm from './DeleteConfirm.tsx'

type AudioPlayerProps = {
  label: string
  seconds: number
  createdAt: string
  load: () => Promise<Blob>
  onDelete?: () => Promise<unknown>
  children?: ReactNode // a situação do envio
}

// Um áudio para ouvir: tocar, a barra e o tempo. Só um toca por vez.
export default function AudioPlayer({
  label,
  seconds,
  createdAt,
  load,
  onDelete,
  children,
}: AudioPlayerProps) {
  const audio = useRef<HTMLAudioElement>(null)
  const url = useRef('')
  const [playing, setPlaying] = useState(false)
  const [time, setTime] = useState(0)
  const [confirming, setConfirming] = useState(false)

  useEffect(() => () => URL.revokeObjectURL(url.current), [])

  const toggle = useAction(async () => {
    if (!audio.current) return
    if (!audio.current.paused) return audio.current.pause()
    if (!url.current) {
      const blob = await load()
      if (!audio.current) return
      url.current = URL.createObjectURL(blob)
      audio.current.src = url.current
      audio.current.currentTime = time
    }
    // No celular, o primeiro toque pode só baixar; o seguinte toca.
    await audio.current.play().catch(() => {})
  })

  function seek(next: number) {
    setTime(next)
    if (url.current && audio.current) audio.current.currentTime = next
  }

  return (
    <li className={styles.observation}>
      <div className={styles.player}>
        <button
          type="button"
          className={styles.play}
          aria-label={`${playing ? 'Pausar' : 'Tocar'} ${label}`}
          disabled={toggle.pending}
          onClick={toggle.run}
        >
          {playing ? (
            <Pause size={20} aria-hidden />
          ) : (
            <Play size={20} aria-hidden />
          )}
        </button>
        <div className={styles.track}>
          <input
            type="range"
            className={styles.bar}
            aria-label={`Posição do ${label}`}
            aria-valuetext={`${formatDuration(time)} de ${formatDuration(seconds)}`}
            min={0}
            max={seconds}
            step="any"
            value={time}
            onChange={(event) => seek(Number(event.target.value))}
          />
          <p className={styles.meta}>
            <span>{formatDuration(time || seconds)}</span>
            <span>às {formatClock(new Date(createdAt))}</span>
          </p>
        </div>
        {onDelete && (
          <button
            type="button"
            className={styles.remove}
            aria-label={`Excluir ${label}`}
            aria-expanded={confirming}
            onClick={() => setConfirming(!confirming)}
          >
            <Trash2 size={18} aria-hidden />
          </button>
        )}
      </div>
      {/* biome-ignore lint/a11y/useMediaCaption: fala gravada, sem legenda */}
      <audio
        ref={audio}
        onPlay={(event) => {
          for (const other of document.querySelectorAll('audio')) {
            if (other !== event.currentTarget) other.pause()
          }
          setPlaying(true)
        }}
        onPause={() => setPlaying(false)}
        onTimeUpdate={(event) => setTime(event.currentTarget.currentTime)}
        onEnded={() => seek(0)}
      />
      {confirming && onDelete && (
        <DeleteConfirm
          question="Excluir este áudio?"
          onConfirm={onDelete}
          onCancel={() => setConfirming(false)}
        />
      )}
      {children}
      <FormError message={toggle.error} />
    </li>
  )
}
