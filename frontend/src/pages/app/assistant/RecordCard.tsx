import { Check, Pill } from 'lucide-react'
import { useState } from 'react'
import { Link } from 'react-router'
import type { Reply } from '../../../api/care.ts'
import { SCREENS } from '../navigation.ts'
import styles from './Assistant.module.css'

type RecordCardProps = { record: NonNullable<Reply['record']> }

// Registro salvo pelo agente, com Editar e Desfazer (seção 6).
export default function RecordCard({ record }: RecordCardProps) {
  const [undone, setUndone] = useState(false)

  return (
    <>
      <div className={styles.record} data-undone={undone}>
        <span className={styles.recordIcon}>
          <Pill size={18} aria-hidden />
        </span>
        <p className={styles.recordText}>
          <strong>{record.title}</strong>
          <span>{undone ? 'Registro desfeito' : record.detail}</span>
        </p>
        {!undone && (
          <div className={styles.recordActions}>
            <Link to={SCREENS.record.to} className={styles.recordAction}>
              Editar
            </Link>
            <button
              type="button"
              className={styles.recordAction}
              onClick={() => setUndone(true)}
            >
              Desfazer
            </button>
          </div>
        )}
      </div>
      <p className={styles.agent}>
        <Check size={14} aria-hidden />
        Agente de registro
      </p>
    </>
  )
}
