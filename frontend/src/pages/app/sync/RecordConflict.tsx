import { useCallback, useState } from 'react'
import {
  type CareRecord,
  getRecord,
  type RecordDraft,
  updateRecord,
} from '../../../api/records.ts'
import FormError from '../../../components/FormError.tsx'
import TextField from '../../../components/TextField.tsx'
import { useFormSubmit } from '../../../hooks/useFormSubmit.ts'
import { dropItems, type OutboxItem } from '../../../offline/outbox.ts'
import { useLoad } from '../patient/useLoad.ts'
import RecordDetails from '../records/RecordDetails.tsx'
import styles from './Sync.module.css'

type RecordConflictProps = { item: OutboxItem; onFixed: () => void }

// O servidor já tem um registro com este id e outro conteúdo: mostra o que
// ficou gravado e deixa trocá-lo, como correção, pelo que está no aparelho.
export default function RecordConflict({ item, onFixed }: RecordConflictProps) {
  const load = useCallback(
    () => getRecord(item.patientId, item.id),
    [item.patientId, item.id],
  )
  const { data: saved } = useLoad<CareRecord>(load)
  const [reason, setReason] = useState('')
  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    if (!saved) return
    await updateRecord(saved, {
      ...(item.payload as RecordDraft),
      correctionReason: reason.trim(),
    })
    await dropItems([item])
    onFixed()
  })
  if (!saved) return null

  return (
    <div className={styles.kept}>
      <p className="label">O que ficou gravado</p>
      <RecordDetails record={saved} />
      {saved.deletedAt ? (
        <p>Este registro foi desfeito.</p>
      ) : (
        <form className={styles.kept} onSubmit={handleSubmit}>
          <TextField
            required
            label="Motivo da correção"
            maxLength={500}
            value={reason}
            onChange={(event) => setReason(event.target.value)}
          />
          <FormError message={error} />
          <button className="button button-secondary" disabled={pending}>
            Corrigir com o que você registrou
          </button>
        </form>
      )}
    </div>
  )
}
