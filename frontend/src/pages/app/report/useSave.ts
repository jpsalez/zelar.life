import { useState } from 'react'
import { CHANGED_MEANWHILE } from '../../../api/http.ts'
import type { SaveReport } from './ReportView.tsx'

// O aviso de conflito aparece junto da ação que não gravou.
export function useSave(onSave: SaveReport) {
  const [conflict, setConflict] = useState('')

  const save: SaveReport = async (change) => {
    setConflict('')
    const saved = await onSave(change)
    if (!saved) setConflict(CHANGED_MEANWHILE)
    return saved
  }

  return { conflict, save, clearConflict: () => setConflict('') }
}
