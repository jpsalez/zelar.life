import { Pencil, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { deleteFact, type Fact } from '../../../api/facts.ts'
import DeleteConfirm from '../handoff/DeleteConfirm.tsx'
import { useAppContext } from '../useAppContext.ts'
import styles from './File.module.css'
import { formatDay } from './format.ts'

type FactRowProps = {
  fact: Fact
  onEdit: () => void
  onDeleted: () => Promise<unknown>
}

export default function FactRow({
  fact: { id, text, by, createdAt, canEdit },
  onEdit,
  onDeleted,
}: FactRowProps) {
  const { patient } = useAppContext()
  const [confirming, setConfirming] = useState(false)

  return (
    <li>
      <div className={styles.fact}>
        <div>
          <p>{text}</p>
          <span>
            {by}, {formatDay(createdAt)}
          </span>
        </div>
        {canEdit && (
          <>
            <button
              type="button"
              className={styles.icon}
              aria-label={`Editar: ${text}`}
              onClick={onEdit}
            >
              <Pencil size={18} aria-hidden />
            </button>
            <button
              type="button"
              className={styles.icon}
              aria-label={`Excluir: ${text}`}
              aria-expanded={confirming}
              onClick={() => setConfirming(!confirming)}
            >
              <Trash2 size={18} aria-hidden />
            </button>
          </>
        )}
      </div>
      {confirming && (
        <DeleteConfirm
          question="Excluir isto?"
          onConfirm={async () => {
            await deleteFact(patient.id, id)
            await onDeleted()
          }}
          onCancel={() => setConfirming(false)}
        />
      )}
    </li>
  )
}
