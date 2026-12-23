import { useEffect, useEffectEvent } from 'react'
import styles from './UndoToast.module.css'

const DEFAULT_DURATION_MS = 8000

type UndoToastProps = {
  message: string
  onUndo: () => void
  onExpire: () => void
  duration?: number // em milissegundos
}

// Use `key` para reiniciar a contagem a cada aviso.
export default function UndoToast({
  message,
  onUndo,
  onExpire,
  duration = DEFAULT_DURATION_MS,
}: UndoToastProps) {
  const expire = useEffectEvent(onExpire)

  useEffect(() => {
    const timer = setTimeout(expire, duration)
    return () => clearTimeout(timer)
  }, [duration])

  return (
    <div className={styles.toast} role="status">
      <p>{message}</p>
      <button type="button" className={styles.undo} onClick={onUndo}>
        Desfazer
      </button>
    </div>
  )
}
