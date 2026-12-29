import { useCallback, useState } from 'react'
import type { Handoff } from '../../../api/handoff.ts'
import { errorMessage, hasCode } from '../../../api/http.ts'
import { getDraft } from '../../../api/localHandoff.ts'
import { endShift, type QueuedAudio } from '../../../api/unsentShifts.ts'
import FormError from '../../../components/FormError.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { useRecorderBusy } from '../../../hooks/useRecorder.ts'
import { useOnline, useOutbox } from '../../../offline/useOffline.ts'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import ReasonField from '../records/forms/ReasonField.tsx'
import TalkButton from '../assistant/TalkButton.tsx'
import { useAppContext } from '../useAppContext.ts'
import { forgetDraft, isEdited, useShiftDraft } from './drafts.ts'
import EndShiftDialog from './EndShiftDialog.tsx'
import styles from './Handoff.module.css'
import Observations from './Observations.tsx'
import PendingChoice from './PendingChoice.tsx'
import PlanChanges from './PlanChanges.tsx'
import SummaryField from './SummaryField.tsx'

type DeliverHandoffProps = {
  onSent: (handoff: Handoff | null, note: string, queuedAt?: string) => void
}

const NOTE_MAX_LENGTH = 2000

export default function DeliverHandoff({ onSent }: DeliverHandoffProps) {
  const { patient, activeShift, refreshShift } = useAppContext()
  const isDesktop = useIsDesktop()
  const load = useCallback(() => getDraft(patient.id), [patient.id])
  const { data: draft, failed, reload } = useLoad(load)
  const [{ summary, note, reasons }, updateDraft] = useShiftDraft(
    patient.id,
    activeShift?.id ?? '',
  )
  const [confirming, setConfirming] = useState(false)
  const [outdated, setOutdated] = useState('')
  const [asked, setAsked] = useState(false) // tentou encerrar faltando motivo
  const online = useOnline()

  // Uma pendência que saiu da lista leva o motivo junto.
  const wontDo = (draft?.pending ?? []).flatMap(({ id }) => {
    const reason = reasons[id]
    return reason === undefined
      ? []
      : [{ pendingId: id, reason: reason.trim() }]
  })

  // Nada se encerra no meio de uma gravação. O áudio à espera sai antes do fim.
  const recording = useRecorderBusy()
  const unsent = useOutbox().items.filter(
    (item) =>
      item.kind === 'audio' &&
      item.status === 'rejected' &&
      (item.payload as QueuedAudio).shiftId === activeShift?.id,
  ).length

  const send = useAction(async () => {
    if (!activeShift) return
    try {
      const { handoff, queuedAt } = await endShift(patient.id, activeShift.id, {
        summary: isEdited(summary) ? summary.text : undefined,
        note: note.trim() || undefined,
        decisions: wontDo.map((item) => ({ ...item, decision: 'wontDo' })),
      })
      forgetDraft(activeShift.id)
      onSent(handoff, note.trim(), queuedAt)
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

  const offline = !online || draft.local
  const receiver =
    draft.to ?? (draft.local ? 'quem vem depois' : 'quem organiza o cuidado')
  function confirm() {
    setOutdated('')
    const field = document.querySelector<HTMLElement>('[data-missing] textarea')
    if (!field) return setConfirming(true)
    setAsked(true)
    field.focus({ preventScroll: true })
    field.scrollIntoView({ block: 'center' })
  }

  return (
    <>
      {isDesktop && <h2 className={styles.heading}>Encerrar seu turno</h2>}
      <p className={patientStyles.soft}>
        {!draft.local &&
          (draft.to
            ? `Para ${draft.to}. `
            : 'Sem ninguém escalado; vai para quem organiza o cuidado. ')}
        Você está em turno desde {activeShift?.startedAt}.
        {offline && ' A passagem será enviada quando houver internet.'}
      </p>
      <section className={`card ${styles.stack}`}>
        <h2 className={styles.cardTitle}>Observações</h2>
        <p className={patientStyles.soft}>
          Anote durante o turno. Só chega a quem vem depois quando você
          encerrar.
        </p>
        <ReasonField
          label="Observações"
          placeholder="O que merece atenção"
          maxLength={NOTE_MAX_LENGTH}
          dictation={false}
          value={note}
          onChange={(next) =>
            updateDraft((current) => ({
              note: typeof next === 'function' ? next(current.note) : next,
            }))
          }
        />
        {activeShift && (
          <Observations
            shiftId={activeShift.id}
            draft={draft}
            onChanged={reload}
          />
        )}
      </section>
      <section className={`card ${styles.stack}`}>
        <h2 className={styles.cardTitle}>Ficou pendente</h2>
        <ul className={styles.list}>
          {draft.pending.length === 0 && (
            <li className={styles.item}>Nada ficou pendente.</li>
          )}
          {draft.pending.map((pending) => (
            <PendingChoice
              key={pending.id}
              pending={pending}
              receiver={receiver}
              reason={reasons[pending.id]}
              asked={asked}
              onChange={(reason) =>
                updateDraft((current) => ({
                  reasons: { ...current.reasons, [pending.id]: reason },
                }))
              }
            />
          ))}
        </ul>
      </section>
      {draft.local ? (
        <section className={`card ${styles.stack}`}>
          <h2 className={styles.cardTitle}>Como foi o dia</h2>
          <p className={patientStyles.soft}>
            O resumo é montado com os registros quando a passagem for enviada.
          </p>
        </section>
      ) : (
        <SummaryField
          original={draft.summary}
          summary={summary}
          onChange={(change) =>
            updateDraft((current) => ({ summary: change(current.summary) }))
          }
        />
      )}
      <PlanChanges changes={draft.planChanges} />
      {recording && (
        <p role="status" className={patientStyles.soft}>
          Termine a gravação para encerrar o turno.
        </p>
      )}
      <FormError message={outdated} />
      <div className={styles.primaryBar}>
        <button
          type="button"
          className={`button ${styles.primary}`}
          disabled={recording}
          onClick={confirm}
        >
          Encerrar turno
        </button>
        <TalkButton place="bar" />
      </div>
      <EndShiftDialog
        open={confirming}
        unsent={unsent}
        error={send.error}
        busy={send.pending || recording}
        onConfirm={send.run}
        onClose={() => {
          send.reset()
          setConfirming(false)
        }}
      />
    </>
  )
}
