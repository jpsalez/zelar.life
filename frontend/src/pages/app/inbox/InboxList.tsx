import { useState } from 'react'
import { useNavigate } from 'react-router'
import {
  type InboxAction,
  type InboxItem,
  markRead,
  performAction,
  undoAction,
} from '../../../api/inbox.ts'
import { errorMessage, hasCode } from '../../../api/http.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import UndoToast from '../../../components/UndoToast.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Inbox.module.css'
import InboxDetail from './InboxDetail.tsx'
import InboxRow from './InboxRow.tsx'
import { hasDetail, opensSomething } from './items.ts'

export type InboxSection = { title: string; items: InboxItem[] }

type InboxListProps = {
  sections: InboxSection[]
  onChanged: () => void // busca de novo o que a tela mostra
}

const UNDO_MS = 6000
// Já resolvido por outra tela ou outra pessoa.
const STALE = [
  'action_not_available',
  'question_already_answered',
  'request_closed',
  'shift_not_pending',
  'shift_locked',
  'not_vacant',
  'not_found',
  'already_claimed',
  'item_closed',
]

export default function InboxList({ sections, onChanged }: InboxListProps) {
  const { selectPatient, startShiftFor, refreshSummary } = useAppContext()
  const navigate = useNavigate()
  const [open, setOpen] = useState<InboxItem | null>(null)
  const [undoable, setUndoable] = useState<InboxItem | null>(null)
  const [stale, setStale] = useState('')

  function refresh() {
    refreshSummary()
    onChanged()
  }

  const act = useAction(
    async (item: InboxItem, action: InboxAction, text?: string) => {
      setStale('')
      try {
        const result = await performAction(item.id, action, text)
        setOpen(null)
        if (item.kind === 'volunteer_requested') setUndoable(result)
      } catch (error) {
        if (!hasCode(error, ...STALE)) throw error
        setOpen(null)
        setStale(errorMessage(error))
      }
      refresh()
    },
  )
  const undo = useAction(async (item: InboxItem) => {
    setUndoable(null)
    await undoAction(item.id)
    refresh()
  })

  function goTo(item: InboxItem, to: string) {
    selectPatient(item.patientId)
    navigate(to)
  }

  function openItem(item: InboxItem) {
    act.reset()
    if (!item.read) void markRead(item.id).then(refresh, () => {})
    if (hasDetail(item)) return setOpen(item)
    if (item.kind === 'emergency') return goTo(item, '/tarefas')
    if (opensSomething(item)) goTo(item, item.link)
  }

  function choose(item: InboxItem, action: InboxAction) {
    if (action !== 'start_shift') return act.run(item, action)
    startShiftFor(item.patientId) // leva à passagem, se der certo
  }

  return (
    <>
      <InlineNotice message={stale} />
      {!open && <FormError message={act.error || undo.error} />}
      {sections.map(({ title, items }) => (
        <section key={title}>
          <h2 className="label">{title}</h2>
          <ul className={styles.list}>
            {items.map((item) => (
              <InboxRow
                key={item.id}
                item={item}
                busy={act.pending}
                onOpen={openItem}
                onAct={choose}
              />
            ))}
          </ul>
        </section>
      ))}
      <Sheet
        open={open !== null}
        title={open?.title ?? ''}
        onClose={() => setOpen(null)}
      >
        {open && (
          <InboxDetail
            key={open.id}
            item={open}
            busy={act.pending}
            error={act.error}
            onReply={(text) => act.run(open, 'reply', text)}
          />
        )}
      </Sheet>
      {undoable?.outcome && (
        <UndoToast
          key={undoable.id}
          message={undoable.outcome}
          duration={UNDO_MS}
          onUndo={() => undo.run(undoable)}
          onExpire={() => setUndoable(null)}
        />
      )}
    </>
  )
}
