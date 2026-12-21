import { useEffect, useEffectEvent } from 'react'
import styles from './UndoToast.module.css'

const VISIBLE_MS = 8000

type UndoToastProps = {
  message: string
  onUndo: () => void
  onExpire: () => void
}

// Coloque dentro de um `Dock`. Use `key` para reiniciar a contagem a cada aviso.
export default function UndoToast({
  message,
  onUndo,
  onExpire,
}: UndoToastProps) {
  const expire = useEffectEvent(onExpire)

  useEffect(() => {
    const timer = setTimeout(expire, VISIBLE_MS)
    return () => clearTimeout(timer)
  }, [])

  return (
    <div className={styles.toast} role="status">
      <p>{message}</p>
      <button type="button" className={styles.undo} onClick={onUndo}>
        Desfazer
      </button>
    </div>
  )
}
