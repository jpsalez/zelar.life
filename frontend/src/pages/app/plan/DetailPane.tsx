import type { Medication, Routine } from '../../../api/plan.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import workspace from '../Workspace.module.css'
import { panelFor } from './planPanels.tsx'
import type { PlanHandlers } from './planView.ts'

type DetailPaneProps = PlanHandlers & {
  item: Medication | Routine
  canEdit: boolean
  notice?: string
}

// No computador, o item aberto ao lado da lista.
export default function DetailPane({
  item,
  notice = '',
  ...context
}: DetailPaneProps) {
  const { title, body } = panelFor({ kind: 'detail', item }, context)

  return (
    <section className={workspace.detail} aria-label={title}>
      <h2 className={workspace.title}>{title}</h2>
      <InlineNotice message={notice} />
      {body}
    </section>
  )
}
