import { useEffect, useRef, useState } from 'react'
import { useLocation, useNavigate } from 'react-router'
import {
  cancelShift,
  cancelShiftRequest,
  type Caregiver,
  confirmShift,
  declineShift,
  type Gap,
  type Scope,
  type ServerShift,
  type Shift,
  saveShift,
  type ShiftInput,
  volunteerForGap,
} from '../../../api/schedule.ts'
import { firstName } from '../../../api/auth.ts'
import { CHANGED_MEANWHILE, hasCode } from '../../../api/http.ts'
import FormError from '../../../components/FormError.tsx'
import Sheet from '../../../components/Sheet.tsx'
import UndoToast from '../../../components/UndoToast.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import { addDays } from '../../../utils/date.ts'
import { newId } from '../../../utils/id.ts'
import AssistantBar from '../assistant/AssistantBar.tsx'
import { useAppContext } from '../useAppContext.ts'
import {
  monthName,
  periodTitle,
  remainingGap,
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

const UNDO_MS = 6000

// O aviso curto: o que acabou de ser gravado, com o "Desfazer", ou por que não
// dá para agendar ali.
type Notice = {
  id: string
  message: string
  undo?: () => Promise<unknown>
}

// O que está aberto sobre a escala. Os dois primeiros são cartões ao lado do
// bloco; o formulário e a pergunta de escopo são diálogos. `anchor` é o bloco
// de onde tudo saiu, para devolver o foco a ele.
type Panel = { anchor: HTMLElement | null } & (
  | { kind: 'who'; session: number; gap: Gap }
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
  const [view, setView] = useState<View>(isDesktop ? 'week' : 'day')
  const [date, setDate] = useState(today)
  // Quem veio de "Marcar plantão" já chega no turno novo, com a pessoa.
  const location = useLocation()
  const navigate = useNavigate()
  const askedFor: string | undefined = location.state?.caregiverId
  const [panel, setPanel] = useState<Panel | null>(() =>
    askedFor
      ? {
          kind: 'form',
          session: 0,
          values: blankValues(today, askedFor),
          anchor: null,
        }
      : null,
  )
  // Recarregar ou voltar não reabre.
  useEffect(() => {
    if (askedFor) void navigate('.', { replace: true, state: null })
  }, [askedFor, navigate])
  const [notice, setNotice] = useState<Notice | null>(null)
  const sessions = useRef(0)
  const previousPanel = useRef<Panel | null>(null)

  const canEdit = patient.role === 'responsible'
  const canVolunteer = !canEdit && patient.roles.includes('caregiver')
  const gapAction = canEdit ? 'Agendar' : 'Me prontifico'

  const days = visibleDays(view, date)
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
    mutation.run(async () => {
      const id = await volunteerForGap(patient.id, gap)
      setNotice({
        id,
        message: 'Pedido enviado.',
        undo: () => cancelShiftRequest(patient.id, id),
      })
    })
  }

  function undoNotice() {
    if (!notice?.undo) return
    setNotice(null)
    mutation.run(notice.undo)
  }

  function choose(gap: Gap, caregiver: Caregiver) {
    if (mutation.pending) return
    setPanel(null)
    mutation.run(async () => {
      const [{ id }] = (await saveShift(patient.id, {
        caregiverId: caregiver.id,
        start: gap.start,
        end: gap.end,
        repeat: { kind: 'none' },
        until: null,
      })) as ServerShift[]
      setNotice({
        id,
        // O servidor só avisa quem foi escalado por outra pessoa.
        message:
          caregiver.id === user.id
            ? 'Turno salvo.'
            : `Aviso enviado para ${firstName(caregiver)}.`,
        undo: () => cancelShift(patient.id, id, 'this'),
      })
    })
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

  // Clicar na grade, ou num vago, abre "Quem fica?" com o horário marcado.
  const pickSlot = (gap: Gap, blockAnchor: HTMLElement) =>
    setPanel({
      kind: 'who',
      session: ++sessions.current,
      gap,
      anchor: blockAnchor,
    })

  function openGap(gap: Gap, blockAnchor: HTMLElement) {
    if (canEdit) return pickSlot(remainingGap(gap), blockAnchor)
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
  // Turno que começou ou terminou não muda mais; antes disso, o responsável o
  // altera e quem foi escalado responde por ele.
  const upcoming =
    card?.kind === 'shift' &&
    ['scheduled', 'awaiting_confirmation', 'not_started'].includes(
      card.shift.status,
    )
      ? card.shift
      : null
  const canChange = canEdit && upcoming !== null
  const ownShift = upcoming?.caregiver.id === user.id
  const coverGap = canEdit || canVolunteer ? openGap : undefined

  return (
    <div className={styles.page}>
      <ScheduleHeader
        isDesktop={isDesktop}
        view={view}
        onView={setView}
        title={isDesktop ? 'Escala' : monthName(date)}
        period={periodTitle(view, date, days)}
        onStep={(direction) => setDate(step(view, date, direction))}
        onToday={() => setDate(today)}
        onAdd={canEdit ? createShift : undefined}
      />
      <FormError message={mutation.error} />
      <PendingAnswers schedule={schedule} onChanged={reload} />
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
        highlightId={notice?.id}
        onSelectDay={setDate}
        onShift={openShift}
        onGap={coverGap}
        draft={panel?.kind === 'who' ? panel.gap : undefined}
        onOpenDay={(day) => {
          setDate(day)
          setView('day')
        }}
        onSlot={canEdit ? pickSlot : undefined}
        onPast={() =>
          // O "Desfazer" que está na tela não se perde.
          setNotice((current) =>
            current?.undo
              ? current
              : { id: newId(), message: 'Esse horário já passou.' },
          )
        }
      />

      <ScheduleCard
        open={panel !== null && panel === card}
        title={
          card?.kind === 'who'
            ? 'Quem fica?'
            : (card?.shift.caregiver.name ?? '')
        }
        anchor={card?.anchor ?? null}
        onClose={closeOf('who', 'shift')}
      >
        {card && (
          <ShiftCardContent
            target={card}
            caregivers={caregivers}
            shifts={schedule?.shifts ?? []}
            userId={user.id}
            busy={mutation.pending}
            onChoose={choose}
            onSlot={(gap) =>
              setPanel((current) =>
                current?.kind === 'who' ? { ...current, gap } : current,
              )
            }
            onAdjust={(gap, caregiverId) =>
              openForm(
                valuesFromRange(
                  new Date(gap.start),
                  new Date(gap.end),
                  caregiverId,
                ),
              )
            }
            onEdit={canChange ? (shift) => askScope('edit', shift) : undefined}
            onCancel={
              canChange ? (shift) => askScope('cancel', shift) : undefined
            }
            onConfirm={
              ownShift && upcoming?.status === 'awaiting_confirmation'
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
          />
        )}
      </Sheet>

      {notice && (
        <UndoToast
          key={notice.id}
          message={notice.message}
          duration={UNDO_MS}
          onUndo={notice.undo && undoNotice}
          warning={!notice.undo}
          onExpire={() => setNotice(null)}
        />
      )}
      <AssistantBar />
    </div>
  )
}
