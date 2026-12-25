import { useCallback, useState } from 'react'
import {
  closeShift,
  getHandoffDraft,
  type Handoff,
} from '../../../api/handoff.ts'
import { errorMessage, hasCode } from '../../../api/http.ts'
import FormError from '../../../components/FormError.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import dialogStyles from '../plan/DialogForm.module.css'
import PlanSection from '../plan/PlanSection.tsx'
import ReasonField from '../records/forms/ReasonField.tsx'
import { useAppContext } from '../useAppContext.ts'
import { forgetDraft, isEdited, useShiftDraft } from './drafts.ts'
import styles from './Handoff.module.css'
import PendingChoice from './PendingChoice.tsx'
import PlanChanges from './PlanChanges.tsx'
import SummaryField from './SummaryField.tsx'

type DeliverHandoffProps = {
  onSent: (handoff: Handoff | null, note: string) => void
}

const NOTE_MAX_LENGTH = 2000

export default function DeliverHandoff({ onSent }: DeliverHandoffProps) {
  const { patient, activeShift, refreshShift } = useAppContext()
  const load = useCallback(() => getHandoffDraft(patient.id), [patient.id])
  const { data: draft, failed, reload } = useLoad(load)
  const [{ summary, note, reasons }, updateDraft] = useShiftDraft(
    patient.id,
    activeShift?.id ?? '',
  )
  const [confirming, setConfirming] = useState(false)
  const [outdated, setOutdated] = useState('')

  // Uma pendência que saiu da lista leva o motivo junto.
  const wontDo = (draft?.pending ?? []).flatMap(({ id }) => {
    const reason = reasons[id]
    return reason === undefined
      ? []
      : [{ pendingId: id, reason: reason.trim() }]
  })
  const missingReason = wontDo.some(({ reason }) => !reason)

  const send = useAction(async () => {
    if (!activeShift) return
    try {
      const { handoff } = await closeShift(patient.id, activeShift.id, {
        summary: isEdited(summary) ? summary.text : undefined,
        note: note.trim() || undefined,
        decisions: wontDo.map((item) => ({ ...item, decision: 'wontDo' })),
      })
      forgetDraft(activeShift.id)
      onSent(handoff, note.trim())
      refreshShift()
    } catch (error) {
      // A tarefa mudou: a pessoa confere antes de tentar de novo.
      if (hasCode(error, 'handoff_outdated')) {
        setConfirming(false)
        setOutdated(errorMessage(error))
        await reload()
        return
      }
      // Já foi encerrado em outro lugar.
      if (hasCode(error, 'shift_not_active')) refreshShift()
      throw error
    }
  })

  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não consegui carregar a passagem."
        onRetry={reload}
      />
    )
  }
  if (!draft) {
    return <StatusMessage kind="loading" message="Carregando a passagem…" />
  }

  return (
    <>
      <SummaryField
        original={draft.summary}
        summary={summary}
        onChange={(change) =>
          updateDraft((current) => ({ summary: change(current.summary) }))
        }
      />
      <PlanChanges changes={draft.planChanges} />
      <PlanSection title="Pendências">
        {draft.pending.length === 0 && (
          <li className={styles.item}>Nada ficou pendente.</li>
        )}
        {draft.pending.map((pending) => (
          <PendingChoice
            key={pending.id}
            pending={pending}
            reason={reasons[pending.id]}
            onChange={(reason) =>
              updateDraft((current) => ({
                reasons: { ...current.reasons, [pending.id]: reason },
              }))
            }
          />
        ))}
      </PlanSection>
      <h2 className="label">Recado</h2>
      <ReasonField
        label="Recado"
        placeholder="Para quem vem depois"
        maxLength={NOTE_MAX_LENGTH}
        value={note}
        onChange={(next) =>
          updateDraft((current) => ({
            note: typeof next === 'function' ? next(current.note) : next,
          }))
        }
      />
      <p className={patientStyles.soft}>
        Próximo: {draft.to ?? 'sem ninguém escalado; vai para o responsável'}
      </p>
      {missingReason && (
        <p className={patientStyles.soft}>
          Falta o motivo do que não será feito.
        </p>
      )}
      <FormError message={outdated} />
      <button
        type="button"
        className="button"
        disabled={missingReason}
        onClick={() => {
          setOutdated('')
          setConfirming(true)
        }}
      >
        Encerrar turno
      </button>
      <Sheet
        open={confirming}
        size="dialog"
        title="Encerrar seu turno?"
        onClose={() => {
          send.reset()
          setConfirming(false)
        }}
      >
        <div className={dialogStyles.dialog}>
          <p className={dialogStyles.text}>
            Você está em turno com {patient.name} desde {activeShift?.startedAt}
            .
          </p>
          <FormError message={send.error} />
          <div className={dialogStyles.actions}>
            <button
              type="button"
              className="button button-secondary"
              onClick={() => setConfirming(false)}
            >
              Voltar
            </button>
            <button
              type="button"
              className="button"
              disabled={send.pending}
              onClick={send.run}
            >
              Encerrar turno
            </button>
          </div>
        </div>
      </Sheet>
    </>
  )
}
