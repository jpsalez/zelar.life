import { Fragment, useState } from 'react'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import { panelFor } from './planPanels.tsx'
import type { PlanHandlers, View } from './planView.ts'

type PlanSheetProps = PlanHandlers & {
  view: View | null
  canEdit: boolean
}

// Um painel só para tudo o que abre sobre a lista: o conteúdo troca e o painel
// continua aberto, e o foco volta ao botão de onde saiu quando ele fecha.
export default function PlanSheet({
  view,
  canEdit,
  ...handlers
}: PlanSheetProps) {
  // Cada abertura é uma sessão nova, para o formulário não guardar o que sobrou
  // da anterior. O último conteúdo fica para o painel não esvaziar ao fechar.
  const [last, setLast] = useState(view)
  const [session, setSession] = useState(0)
  const [open, setOpen] = useState(false)
  if (view && view !== last) setLast(view)
  if ((view !== null) !== open) {
    setOpen(view !== null)
    if (view) setSession(session + 1)
  }

  const shown = view ?? last
  const panel = shown && panelFor(shown, { canEdit, ...handlers })

  return (
    <Sheet
      open={view !== null}
      size={panel?.size}
      title={panel?.title ?? ''}
      onClose={handlers.onClose}
    >
      <InlineNotice message={shown?.notice ?? ''} />
      <Fragment key={session}>{panel?.body}</Fragment>
    </Sheet>
  )
}
