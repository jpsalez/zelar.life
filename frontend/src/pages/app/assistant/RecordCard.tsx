import { Pill } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import type { Reply } from '../../../api/assistant.ts'
import { firstName } from '../../../api/auth.ts'
import { SCREENS } from '../navigation.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Assistant.module.css'

type RecordCardProps = { record: NonNullable<Reply['record']> }

// Registro salvo pelo agente, com Editar e Desfazer (seção 6).
export default function RecordCard({ record }: RecordCardProps) {
  const { user } = useAppContext()
  const [undone, setUndone] = useState(false)

  return (
    <div className={styles.record}>
      <span className={styles.recordIcon}>
        <Pill size={18} aria-hidden />
      </span>
      <p className={styles.recordText}>
        <strong>{record.title}</strong>
        <span>
          {undone
            ? 'Registro desfeito'
            : `${record.detail} · por ${firstName(user)}`}
        </span>
      </p>
      {!undone && (
        <div className={styles.recordActions}>
          <Link to={SCREENS.tasks.to} className={`link ${styles.textButton}`}>
            Editar
          </Link>
          <button
            type="button"
            className={`link ${styles.textButton}`}
            onClick={() => setUndone(true)}
          >
            Desfazer
          </button>
        </div>
      )}
    </div>
  )
}
