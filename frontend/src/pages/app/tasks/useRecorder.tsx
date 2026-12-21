import { useState } from 'react'
import {
  type CareRecord,
  type RecordDraft,
  saveRecord,
  undoRecord,
  updateRecord,
} from '../../../api/records.ts'
import UndoToast from '../../../components/UndoToast.tsx'

export const SAVE_ERROR = 'Não consegui salvar. Tente de novo.'

// Grava e edita registros e oferece o "Desfazer". `onChange` avisa a tela de
// que algo mudou, para recarregar.
export function useRecorder(patientId: string, onChange: () => void) {
  const [last, setLast] = useState<CareRecord | null>(null)

  async function save(draft: RecordDraft, existing?: CareRecord) {
    try {
      if (existing) {
        await updateRecord(existing.id, draft.data, draft.at)
      } else {
        setLast(await saveRecord(patientId, draft))
      }
    } catch {
      throw new Error(SAVE_ERROR)
    }
    onChange()
  }

  async function undo() {
    if (!last) return
    setLast(null)
    await undoRecord(last.id)
    onChange()
  }

  const toast = last && (
    <UndoToast
      key={last.id}
      message="Registrado."
      onUndo={undo}
      onExpire={() => setLast(null)}
    />
  )

  return { save, toast }
}
