import { useState } from 'react'
import { type CareRecord, isSkipped } from '../../../api/records.ts'
import DeleteConfirm from '../handoff/DeleteConfirm.tsx'
import styles from './RecordDetails.module.css'

type RecordActionsProps = {
  record: CareRecord
  onEdit?: () => void // na lista de registros, abre o formulário
  onSwitch: () => void // troca "feito" por "não feito", ou o contrário
  onDelete: () => Promise<unknown>
}

export default function RecordActions({
  record,
  onEdit,
  onSwitch,
  onDelete,
}: RecordActionsProps) {
  const [confirming, setConfirming] = useState(false)

  if (confirming) {
    return (
      <div className={styles.confirm}>
        <DeleteConfirm
          question="Apagar este registro?"
          action="Apagar"
          onConfirm={onDelete}
          onCancel={() => setConfirming(false)}
        />
      </div>
    )
  }
  return (
    <div className={styles.actions}>
      {onEdit && (
        <button type="button" className="text-action" onClick={onEdit}>
          Corrigir
        </button>
      )}
      <button type="button" className="text-action" onClick={onSwitch}>
        {isSkipped(record) ? 'Marcar como feito' : 'Marcar como não feito'}
      </button>
      <button
        type="button"
        className="text-action"
        onClick={() => setConfirming(true)}
      >
        Apagar registro
      </button>
    </div>
  )
}
