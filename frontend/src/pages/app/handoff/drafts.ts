import { useState } from 'react'
import { onUserChange } from '../../../api/session.ts'

// `base` é o resumo por regra de quando a pessoa começou a mexer.
export type Summary = { base: string; text: string }

export type ShiftDraft = {
  patientId: string
  summary: Summary | null
  note: string
  reasons: Record<string, string | undefined> // só o que não será feito
}

// O que foi digitado sobrevive à troca de aba e de tela, até o envio.
const drafts = new Map<string, ShiftDraft>()
onUserChange(() => drafts.clear())

export const isEdited = (summary: Summary | null): summary is Summary =>
  summary !== null && summary.text.trim() !== summary.base.trim()

export const forgetDraft = (shiftId: string) => {
  drafts.delete(shiftId)
}

const typedText = ({ note, summary, reasons }: ShiftDraft) =>
  [note, isEdited(summary) ? summary.text : '', ...Object.values(reasons)]
    .filter((text) => text?.trim())
    .join('\n\n')

// O que foi digitado em turnos do paciente que já não estão em andamento.
export const unsentDrafts = (patientId: string, activeShiftId?: string) =>
  [...drafts]
    .filter(
      ([shiftId, draft]) =>
        draft.patientId === patientId && shiftId !== activeShiftId,
    )
    .map(([shiftId, draft]) => ({ shiftId, text: typedText(draft) }))
    .filter(({ text }) => text)

export function useShiftDraft(patientId: string, shiftId: string) {
  const empty = { patientId, summary: null, note: '', reasons: {} }
  const [draft, setDraft] = useState<ShiftDraft>(
    () => drafts.get(shiftId) ?? empty,
  )
  function update(change: (current: ShiftDraft) => Partial<ShiftDraft>) {
    const current = drafts.get(shiftId) ?? draft
    const next = { ...current, ...change(current) }
    drafts.set(shiftId, next)
    setDraft(next)
  }
  return [draft, update] as const
}
