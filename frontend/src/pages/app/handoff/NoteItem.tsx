import { Trash2 } from 'lucide-react'
import { useState } from 'react'
import type { HandoffNote } from '../../../api/handoff.ts'
import { formatClock } from '../../../utils/date.ts'
import styles from './Audio.module.css'
import DeleteConfirm from './DeleteConfirm.tsx'

type NoteItemProps = {
  note: HandoffNote
  onDelete?: () => Promise<unknown>
}

// Uma observação de texto, no meio dos áudios.
export default function NoteItem({
  note: { text, createdAt },
  onDelete,
}: NoteItemProps) {
  const [confirming, setConfirming] = useState(false)

  return (
    <li className={styles.observation}>
      <div className={styles.player}>
        <div className={styles.note}>
          <p>{text}</p>
          <span className={styles.meta}>
            às {formatClock(new Date(createdAt))}
          </span>
        </div>
        {onDelete && (
          <button
            type="button"
            className={styles.remove}
            aria-label={`Excluir observação: ${text}`}
            aria-expanded={confirming}
            onClick={() => setConfirming(!confirming)}
          >
            <Trash2 size={18} aria-hidden />
          </button>
        )}
      </div>
      {confirming && onDelete && (
        <DeleteConfirm
          question="Excluir esta observação?"
          onConfirm={onDelete}
          onCancel={() => setConfirming(false)}
        />
      )}
    </li>
  )
}
