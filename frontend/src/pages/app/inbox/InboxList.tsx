import { type ReactNode, useState } from 'react'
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
import { useIsDesktop } from '../../../hooks/useIsDesktop.ts'
import workspace from '../Workspace.module.css'
import { useAppContext } from '../useAppContext.ts'
import DeclineDialog from './DeclineDialog.tsx'
import styles from './Inbox.module.css'
import InboxRow from './InboxRow.tsx'
import ItemPanel from './ItemPanel.tsx'
import {
  destinationOf,
  doseDateOf,
  hasDetail,
  needsDetail,
  opensSomething,
} from './items.ts'

export type InboxSection = {
  title?: string
  items: InboxItem[]
  footer?: ReactNode // o que não é aviso, no fim da parte
}

type InboxListProps = {
  sections: InboxSection[]
  onChanged: () => void // busca de novo o que a tela mostra
  sideBySide?: boolean // no computador, o detalhe abre ao lado da lista
  header?: ReactNode // acima da lista
  children?: ReactNode // abaixo da lista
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

export default function InboxList({
  sections,
  onChanged,
  sideBySide = false,
  header,
  children,
}: InboxListProps) {
  const { selectPatient, startShiftFor, refreshSummary } = useAppContext()
  const navigate = useNavigate()
  const isDesktop = useIsDesktop()
  const split = sideBySide && isDesktop
  const [openId, setOpenId] = useState('')
  const [declining, setDeclining] = useState<InboxItem | null>(null)
  const [undoable, setUndoable] = useState<InboxItem | null>(null)
  const [done, setDone] = useState('')
  const [stale, setStale] = useState('')
  const items = sections.flatMap((section) => section.items)
  const chosen = items.find(({ id }) => id === openId)
  const open = chosen ?? (split ? items[0] : undefined)
  // O erro aparece junto do que foi tocado: no detalhe ou acima da lista.
  const inPanel = split ? chosen !== undefined : open !== undefined

  function refresh() {
    refreshSummary()
    onChanged()
  }

  const act = useAction(
    async (item: InboxItem, action: InboxAction, text?: string) => {
      setDone('')
      setStale('')
      try {
        const result = await performAction(item.id, action, text)
        setOpenId('')
        if (item.kind === 'volunteer_requested') setUndoable(result)
        else if (action === 'reply') setDone('Resposta enviada.')
        else setDone(result.outcome ?? '')
      } catch (error) {
        if (!hasCode(error, ...STALE)) throw error
        setOpenId('')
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

  function read(item: InboxItem) {
    act.reset()
    if (!item.read) void markRead(item.id).then(refresh, () => {})
  }

  function follow(item: InboxItem) {
    if (!opensSomething(item)) return
    selectPatient(item.patientId)
    // No computador, Tarefas abre no dia da dose: o atraso pode ser de ontem.
    const date = isDesktop ? doseDateOf(item) : undefined
    const recordId =
      item.kind === 'record_to_check' ? item.subjectId : undefined
    navigate(destinationOf(item), {
      state: (date || recordId) && {
        date,
        recordId,
        patientId: item.patientId,
      },
    })
  }

  function openItem(item: InboxItem) {
    read(item)
    if (split || needsDetail(item)) return setOpenId(item.id)
    follow(item)
  }

  function choose(item: InboxItem, action: InboxAction, text?: string) {
    act.reset()
    if (action === 'view' || action === 'reply') {
      if (text !== undefined) return act.run(item, action, text)
      read(item)
      if (hasDetail(item)) return setOpenId(item.id)
      return follow(item)
    }
    if (action === 'decline_shift') return setDeclining(item)
    if (action === 'start_shift') return startShiftFor(item.patientId) // leva à passagem, se der certo
    act.run(item, action)
  }

  const panel = (item: InboxItem) => (
    <ItemPanel
      key={item.id}
      item={item}
      busy={act.pending}
      error={inPanel ? act.error : ''}
      onAct={(target, action, text) => {
        setOpenId(target.id)
        choose(target, action, text)
      }}
    />
  )

  const list = (
    <>
      {header}
      <InlineNotice message={stale} />
      <InlineNotice message={done} done />
      {!inPanel && <FormError message={act.error || undo.error} />}
      {sections.map(({ title, items, footer }) => (
        <section key={title ?? ''}>
          {title && (
            <h2 className={split ? workspace.group : `label ${styles.day}`}>
              {title}
            </h2>
          )}
          <ul className={styles.list}>
            {items.map((item) => (
              <InboxRow
                key={item.id}
                item={item}
                busy={act.pending}
                selected={split && item.id === open?.id}
                openable={split}
                onOpen={openItem}
                onAct={(target, action) => {
                  setOpenId('')
                  choose(target, action)
                }}
              />
            ))}
          </ul>
          {footer}
        </section>
      ))}
      {children}
    </>
  )

  return (
    <>
      {split ? (
        <div className={workspace.workspace}>
          <div className={`${workspace.list} ${styles.column}`}>{list}</div>
          {open && (
            <section
              key={open.id}
              className={`${workspace.detail} ${styles.beside}`}
              aria-label="Aviso aberto"
              // Um aviso que chega não troca o que está sendo respondido.
              onInput={() => setOpenId(open.id)}
            >
              <h2 className={workspace.title}>{open.title}</h2>
              {panel(open)}
            </section>
          )}
        </div>
      ) : (
        <div className={styles.column}>{list}</div>
      )}
      <Sheet
        open={!split && open !== undefined}
        title={open?.title ?? ''}
        onClose={() => setOpenId('')}
      >
        {!split && open && panel(open)}
      </Sheet>
      <DeclineDialog
        item={declining}
        onClose={() => setDeclining(null)}
        onConfirm={(item) => {
          setDeclining(null)
          act.run(item, 'decline_shift')
        }}
      />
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
