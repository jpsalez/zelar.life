import { type ReactNode, useCallback, useState } from 'react'
import { type Handoff, listHandoffs } from '../../../api/handoff.ts'
import FormError from '../../../components/FormError.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { formatMoment } from '../../../utils/date.ts'
import { useLoad } from '../patient/useLoad.ts'
import PlanRow from '../plan/PlanRow.tsx'
import workspace from '../Workspace.module.css'
import { useAppContext } from '../useAppContext.ts'
import styles from './Handoff.module.css'
import HandoffContent from './HandoffContent.tsx'

const title = ({ from, to }: Handoff) =>
  `${from} para ${to ?? 'quem organiza o cuidado'}`

type HandoffHistoryProps = {
  sideBySide: boolean // computador: a passagem abre ao lado
  current?: ReactNode // computador, em turno: a do próprio turno, no alto
}

export default function HandoffHistory({
  sideBySide,
  current,
}: HandoffHistoryProps) {
  const { patient, activeShift } = useAppContext()
  const load = useCallback(
    () => listHandoffs(patient.id).then((page) => ({ page })),
    [patient.id],
  )
  const { data, failed, reload } = useLoad(load)
  // As páginas pedidas depois da primeira.
  const [older, setOlder] = useState<Handoff[]>([])
  const [olderCursor, setOlderCursor] = useState<string | null>()
  const [open, setOpen] = useState<Handoff | null>(null)
  const cursor =
    olderCursor === undefined ? data?.page?.nextCursor : olderCursor
  const more = useAction(async (from: string) => {
    const page = await listHandoffs(patient.id, from)
    if (!page) return
    setOlder((current) => [...current, ...page.items])
    setOlderCursor(page.nextCursor)
  })

  const handoffs = [...(data?.page?.items ?? []), ...older]

  function status() {
    if (failed) {
      return (
        <StatusMessage
          kind="error"
          message="Não consegui carregar as passagens."
          onRetry={reload}
        />
      )
    }
    if (!data) {
      return <StatusMessage kind="loading" message="Carregando as passagens…" />
    }
    if (!data.page) {
      return (
        <StatusMessage
          kind="empty"
          message="Esta tela é para quem cuida e para quem organiza o cuidado."
        />
      )
    }
    return (
      handoffs.length === 0 && (
        <StatusMessage kind="empty" message="Você ainda não tem passagens." />
      )
    )
  }
  const message = status()
  if (message && !current) return message

  const shown = open ?? (sideBySide && !current ? handoffs[0] : null)
  const list = (
    <>
      <h2 className={sideBySide ? workspace.group : styles.heading}>
        Anteriores
      </h2>
      {message || (
        <ul className={`card ${styles.list} ${styles.history}`}>
          {handoffs.map((handoff) => (
            <PlanRow
              key={handoff.id}
              title={title(handoff)}
              lines={[formatMoment(handoff.shiftEnd)]}
              selected={sideBySide && handoff.id === shown?.id}
              onOpen={() => setOpen(handoff)}
            />
          ))}
        </ul>
      )}
      <FormError message={more.error} />
      {cursor && (
        <button
          type="button"
          className={`button button-secondary ${styles.end}`}
          disabled={more.pending}
          onClick={() => more.run(cursor)}
        >
          Mais antigas
        </button>
      )}
    </>
  )

  if (sideBySide) {
    return (
      <div className={workspace.workspace}>
        <div className={`${workspace.list} ${styles.beside}`}>
          {current && (
            <ul className={`card ${styles.list} ${styles.history}`}>
              <PlanRow
                title="Seu turno"
                lines={[`Desde ${activeShift?.startedAt}`]}
                selected={!shown}
                onOpen={() => setOpen(null)}
              />
            </ul>
          )}
          {list}
        </div>
        <section
          key={shown?.id}
          className={`${workspace.detail} ${styles.reading}`}
          aria-label={shown ? title(shown) : 'Seu turno'}
        >
          {shown ? (
            <>
              <h2 className={workspace.title}>{title(shown)}</h2>
              <HandoffContent handoff={shown} />
            </>
          ) : (
            current
          )}
        </section>
      </div>
    )
  }

  return (
    <>
      {list}
      <Sheet
        open={open !== null}
        eyebrow={open ? formatMoment(open.shiftEnd) : ''}
        title={open ? title(open) : ''}
        onClose={() => setOpen(null)}
      >
        {open && <HandoffContent key={open.id} handoff={open} />}
      </Sheet>
    </>
  )
}
