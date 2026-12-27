import { Check, TriangleAlert } from 'lucide-react'
import { useExpire } from '../hooks/useExpire.ts'
import styles from './UndoToast.module.css'

type UndoToastProps = {
  message: string
  onUndo?: () => void // sem ele, só confirma
  warning?: boolean // explica por que não deu, em vez de confirmar
  onExpire: () => void
  duration?: number // em milissegundos
}

// Use `key` para reiniciar a contagem a cada aviso.
export default function UndoToast({
  message,
  onUndo,
  warning,
  onExpire,
  duration,
}: UndoToastProps) {
  useExpire(onExpire, duration)
  const Icon = warning ? TriangleAlert : Check

  return (
    <div className={styles.toast} role="status">
      <Icon size={18} strokeWidth={2.4} aria-hidden />
      <p>{message}</p>
      {onUndo && (
        <button type="button" className={styles.undo} onClick={onUndo}>
          Desfazer
        </button>
      )}
    </div>
  )
}
