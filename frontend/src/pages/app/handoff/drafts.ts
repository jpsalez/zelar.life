import { useEffect, useState } from 'react'
import { getActiveShift } from '../../../api/schedule.ts'
import { onUserChange } from '../../../api/session.ts'
import {
  isOwned,
  readAll,
  readOne,
  remove,
  write,
} from '../../../offline/db.ts'

// `base` é o resumo por regra de quando a pessoa começou a mexer.
export type Summary = { base: string; text: string }

export type ShiftDraft = {
  patientId: string
  shiftId: string
  summary: Summary | null
  note: string
  reasons: Record<string, string | undefined> // só o que não será feito
}

// O que foi digitado sobrevive à troca de tela e a fechar o app, até o envio.
const drafts = new Map<string, ShiftDraft>()
onUserChange(() => drafts.clear())
const keyOf = (shiftId: string) => `draft:${shiftId}`

export const isEdited = (summary: Summary | null): summary is Summary =>
  summary !== null && summary.text.trim() !== summary.base.trim()

export const forgetDraft = (shiftId: string) => {
  drafts.delete(shiftId)
  void remove('meta', keyOf(shiftId)).catch(() => {})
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

// O que foi digitado em turnos encerrados com o app fechado (pelo sistema ou
// por outra pessoa) só está no aparelho: traz para a Passagem mostrar.
async function restoreEnded() {
  if (!(await isOwned())) return
  const active = await getActiveShift()
  for (const kept of await readAll<ShiftDraft | string>('meta')) {
    if (typeof kept === 'string' || !kept.shiftId) continue
    if (kept.shiftId !== active?.id && !drafts.has(kept.shiftId)) {
      drafts.set(kept.shiftId, kept)
    }
  }
}

export function useEndedDrafts() {
  const [, setRestored] = useState(false)
  useEffect(() => {
    void restoreEnded().then(
      () => setRestored(true),
      () => {},
    )
  }, [])
}

export function useShiftDraft(patientId: string, shiftId: string) {
  const empty = { patientId, shiftId, summary: null, note: '', reasons: {} }
  const [draft, setDraft] = useState<ShiftDraft>(
    () => drafts.get(shiftId) ?? empty,
  )
  useEffect(() => {
    if (!shiftId || drafts.has(shiftId)) return
    async function restore() {
      if (!(await isOwned())) return
      const kept = await readOne<ShiftDraft>('meta', keyOf(shiftId))
      if (!kept || drafts.has(shiftId)) return
      drafts.set(shiftId, kept)
      setDraft(kept)
    }
    void restore().catch(() => {})
  }, [shiftId])

  function update(change: (current: ShiftDraft) => Partial<ShiftDraft>) {
    const current = drafts.get(shiftId) ?? draft
    const next = { ...current, ...change(current) }
    drafts.set(shiftId, next)
    setDraft(next)
    void write('meta', keyOf(shiftId), next).catch(() => {})
  }
  return [draft, update] as const
}
