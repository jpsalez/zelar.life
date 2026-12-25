import { useCallback, useState } from 'react'
import { type Handoff, listHandoffs } from '../../../api/handoff.ts'
import FormError from '../../../components/FormError.tsx'
import Sheet from '../../../components/Sheet.tsx'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { formatMoment } from '../../../utils/date.ts'
import { useLoad } from '../patient/useLoad.ts'
import PlanRow from '../plan/PlanRow.tsx'
import PlanSection from '../plan/PlanSection.tsx'
import { useAppContext } from '../useAppContext.ts'
import HandoffContent from './HandoffContent.tsx'

const title = ({ from, to }: Handoff) => `${from} → ${to ?? 'responsável'}`

export default function HandoffHistory() {
  const { patient } = useAppContext()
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
        message="Esta tela é para quem cuida e para o responsável."
      />
    )
  }

  const handoffs = [...data.page.items, ...older]
  if (handoffs.length === 0) {
    return (
      <StatusMessage kind="empty" message="Você ainda não tem passagens." />
    )
  }

  return (
    <>
      <PlanSection title="Passagens anteriores">
        {handoffs.map((handoff) => (
          <PlanRow
            key={handoff.id}
            title={title(handoff)}
            lines={[formatMoment(handoff.shiftEnd)]}
            onOpen={() => setOpen(handoff)}
          />
        ))}
      </PlanSection>
      <FormError message={more.error} />
      {cursor && (
        <button
          type="button"
          className="button button-secondary"
          disabled={more.pending}
          onClick={() => more.run(cursor)}
        >
          Mais antigas
        </button>
      )}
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
