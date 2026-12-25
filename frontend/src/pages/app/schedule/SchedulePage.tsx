import { useEffect, useRef, useState } from 'react'
import {
  cancelShift,
  cancelShiftRequest,
  type Caregiver,
  confirmShift,
  declineShift,
  type Gap,
  type Scope,
  type Shift,
  saveShift,
  type ShiftInput,
  volunteerForGap,
} from '../../../api/schedule.ts'
import { CHANGED_MEANWHILE, hasCode } from '../../../api/http.ts'
import FormError from '../../../components/FormError.tsx'
import Sheet from '../../../components/Sheet.tsx'
import UndoToast from '../../../components/UndoToast.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { addDays, toISODate } from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import {
  isPast,
  periodLabel,
  periodTitle,
  step,
  successorOf,
  type View,
  visibleDays,
} from './dates.ts'
import {
  blankValues,
  type FormValues,
  valuesFromRange,
  valuesFromShift,
} from './formValues.ts'
import GapsPanel from './GapsPanel.tsx'
import PendingAnswers from './PendingAnswers.tsx'
import ScheduleBody from './ScheduleBody.tsx'
import ScheduleCard from './ScheduleCard.tsx'
import ScheduleHeader from './ScheduleHeader.tsx'
import styles from './SchedulePage.module.css'
import ScopeDialog, { type ScopeAction } from './ScopeDialog.tsx'
import ShiftCardContent from './ShiftCardContent.tsx'
import ShiftForm from './ShiftForm.tsx'
import { useCaregivers } from './useCaregivers.ts'
import { useLastValue } from './useLastValue.ts'
import { useSchedule } from './useSchedule.ts'

const REQUEST_UNDO_MS = 6000

// O que está aberto sobre a escala. Os dois primeiros são cartões ao lado do
// bloco; o formulário e a pergunta de escopo são diálogos. `anchor` é o bloco
// de onde tudo saiu, para devolver o foco a ele.
type Panel = { anchor: HTMLElement | null } & (
  | { kind: 'who'; gap: Gap }
  | { kind: 'shift'; shift: Shift }
  | {
      kind: 'form'
      session: number
      values: FormValues
      shift?: Shift
      scope?: Scope
      notice?: string // o turno mudou enquanto se editava
    }
  | { kind: 'scope'; action: ScopeAction; shift: Shift }
)

export default function SchedulePage() {
  const { patient, today, user, refreshSummary } = useAppContext()
  const isDesktop = useIsDesktop()
  const [view, setView] = useState<View>('week')
  const [date, setDate] = useState(today)
  const [panel, setPanel] = useState<Panel | null>(null)
  const [requestedId, setRequestedId] = useState<string | null>(null)
  const sessions = useRef(0)
  const previousPanel = useRef<Panel | null>(null)

  const canEdit = patient.role === 'responsible'
  const canVolunteer = !canEdit && patient.roles.includes('caregiver')
  const gapAction = canEdit ? 'Cobrir' : 'Me prontifico'

  const days = visibleDays(view, date)
  const weekDays = visibleDays('week', date)
  const { schedule, failed, reload, retry } = useSchedule(
    patient.id,
    days[0],
    addDays(days[days.length - 1], 1),
  )
  const caregivers = useCaregivers(patient.id, canEdit)
  const mutation = useAction(async (change: () => Promise<unknown>) => {
    try {
      await change()
    } finally {
      // Também na recusa: a escala mostra como ficou.
      await reload()
      refreshSummary()
    }
  })

  // Ao fechar tudo, o foco volta ao bloco de onde o painel saiu.
  useEffect(() => {
    const anchor = previousPanel.current?.anchor
    previousPanel.current = panel
    if (panel || !anchor) return
    requestAnimationFrame(() => anchor.focus())
  }, [panel])

  const weekGaps =
    schedule?.gaps.filter(
      ({ start, end }) =>
        weekDays.includes(toISODate(new Date(start))) && !isPast(end),
    ) ?? null

  const closeOf =
    (...kinds: Panel['kind'][]) =>
    () =>
      setPanel((current) =>
        current && kinds.includes(current.kind) ? null : current,
      )
  const anchor = panel?.anchor ?? null
  const firstCaregiver = caregivers[0]?.id ?? ''

  function openForm(
    values: FormValues,
    shift?: Shift,
    scope?: Scope,
    notice?: string,
  ) {
    setPanel({
      notice,
      kind: 'form',
      session: ++sessions.current,
      values,
      shift,
      scope,
      anchor,
    })
  }

  function createShift() {
    openForm(blankValues(date, firstCaregiver))
  }

  function volunteer(gap: Gap) {
    if (mutation.pending) return
    mutation.run(async () =>
      setRequestedId(await volunteerForGap(patient.id, gap)),
    )
  }

  function undoRequest() {
    if (!requestedId) return
    setRequestedId(null)
    mutation.run(() => cancelShiftRequest(patient.id, requestedId))
  }

  function choose(gap: Gap, caregiver: Caregiver) {
    if (mutation.pending) return
    setPanel(null)
    mutation.run(() =>
      saveShift(patient.id, {
        caregiverId: caregiver.id,
        start: gap.start,
        end: gap.end,
        repeat: { kind: 'none' },
        until: null,
      }),
    )
  }

  function edit(shift: Shift, scope?: Scope, notice?: string) {
    const values = valuesFromShift(shift)
    openForm(
      scope === 'this' ? { ...values, repeat: 'none', until: '' } : values,
      shift,
      scope,
      notice,
    )
  }

  function confirm(shift: Shift, scope: Scope) {
    setPanel(null)
    mutation.run(() => confirmShift(patient.id, shift.id, scope))
  }

  function askScope(action: ScopeAction, shift: Shift) {
    if (action === 'edit' && !shift.seriesId) return edit(shift)
    if (action === 'confirm' && !shift.seriesId) return confirm(shift, 'this')
    setPanel({ kind: 'scope', action, shift, anchor })
  }

  function decideScope(scope: Scope) {
    if (panel?.kind !== 'scope') return
    const { action, shift } = panel
    if (action === 'edit') return edit(shift, scope)
    if (action === 'confirm') return confirm(shift, scope)
    setPanel(null)
    const change = action === 'cancel' ? cancelShift : declineShift
    mutation.run(() => change(patient.id, shift.id, scope))
  }

  async function submit(input: ShiftInput) {
    const editing = panel?.kind === 'form' ? panel : null
    try {
      await saveShift(patient.id, input, editing?.shift, editing?.scope)
    } catch (error) {
      if (!hasCode(error, 'conflict') || !editing?.shift) throw error
      const fresh = await reload()
      const current = fresh && successorOf(editing.shift, fresh.shifts)
      if (!current) throw new Error(`${CHANGED_MEANWHILE} Confira a escala.`)
      return edit(current, editing.scope, CHANGED_MEANWHILE)
    }
    await reload()
    setPanel(null)
  }

  function openGap(gap: Gap, blockAnchor: HTMLElement) {
    if (canEdit) return setPanel({ kind: 'who', gap, anchor: blockAnchor })
    volunteer(gap)
  }

  const openShift = (shift: Shift, blockAnchor: HTMLElement) =>
    setPanel({ kind: 'shift', shift, anchor: blockAnchor })

  // Cada painel guarda o último conteúdo, para não esvaziar ao fechar.
  const card = useLastValue(
    panel?.kind === 'who' || panel?.kind === 'shift' ? panel : null,
  )
  const form = useLastValue(panel?.kind === 'form' ? panel : null)
  const scope = useLastValue(panel?.kind === 'scope' ? panel : null)
  // Turno que começou ou terminou não muda mais.
  const canChange =
    canEdit &&
    card?.kind === 'shift' &&
    ['scheduled', 'awaiting_confirmation', 'not_started'].includes(
      card.shift.status,
    )
  // Quem foi escalado responde pelo próprio turno enquanto ele não começa.
  const ownShift =
    card?.kind === 'shift' &&
    card.shift.caregiver.id === user.id &&
    ['scheduled', 'awaiting_confirmation', 'not_started'].includes(
      card.shift.status,
    )
  const coverGap = canEdit || canVolunteer ? openGap : undefined

  return (
    <div className={styles.page} data-day>
      <div className={styles.center}>
        <ScheduleHeader
          view={view}
          onView={setView}
          title={periodTitle(view, date, days)}
          onStep={(direction) => setDate(step(view, date, direction))}
          onToday={() => setDate(today)}
          onAdd={canEdit ? createShift : undefined}
        />
        <FormError message={mutation.error} />
        <PendingAnswers schedule={schedule} onChanged={reload} />
        <div className={styles.body}>
          <ScheduleBody
            schedule={schedule}
            failed={failed}
            onRetry={retry}
            view={view}
            isDesktop={isDesktop}
            days={days}
            date={date}
            today={today}
            busy={mutation.pending}
            gapAction={gapAction}
            onSelectDay={setDate}
            onShift={openShift}
            onGap={coverGap}
            onCreate={canEdit ? createShift : undefined}
          />
        </div>
      </div>
      {isDesktop && (
        <GapsPanel
          gaps={weekGaps}
          busy={mutation.pending}
          gapAction={gapAction}
          onGap={coverGap}
        />
      )}

      <ScheduleCard
        open={panel !== null && panel === card}
        title={
          card?.kind === 'who'
            ? periodLabel(card.gap)
            : (card?.shift.caregiver.name ?? '')
        }
        anchor={card?.anchor ?? null}
        onClose={closeOf('who', 'shift')}
      >
        {card && (
          <ShiftCardContent
            target={card}
            caregivers={caregivers}
            busy={mutation.pending}
            onChoose={choose}
            onAdjust={(gap) =>
              openForm(
                valuesFromRange(
                  new Date(gap.start),
                  new Date(gap.end),
                  firstCaregiver,
                ),
              )
            }
            onEdit={canChange ? (shift) => askScope('edit', shift) : undefined}
            onCancel={
              canChange ? (shift) => askScope('cancel', shift) : undefined
            }
            onConfirm={
              ownShift && card.shift.status === 'awaiting_confirmation'
                ? (shift) => askScope('confirm', shift)
                : undefined
            }
            onDecline={
              ownShift ? (shift) => askScope('decline', shift) : undefined
            }
          />
        )}
      </ScheduleCard>

      <ScopeDialog
        open={panel !== null && panel === scope}
        action={scope?.action ?? 'edit'}
        shift={scope?.shift ?? null}
        onChoose={decideScope}
        onClose={closeOf('scope')}
      />
      <Sheet
        open={panel !== null && panel === form}
        size="form"
        title={form?.shift ? 'Editar turno' : 'Novo turno'}
        onClose={closeOf('form')}
      >
        {form && (
          <ShiftForm
            key={form.session}
            notice={form.notice}
            initial={form.values}
            caregivers={caregivers}
            shifts={schedule?.shifts ?? []}
            editingId={form.shift?.id}
            hideRepeat={form.scope === 'this'}
            onSubmit={submit}
            onCancel={() => setPanel(null)}
          />
        )}
      </Sheet>

      {requestedId && (
        <UndoToast
          key={requestedId}
          message="Pedido enviado."
          duration={REQUEST_UNDO_MS}
          onUndo={undoRequest}
          onExpire={() => setRequestedId(null)}
        />
      )}
    </div>
  )
}
