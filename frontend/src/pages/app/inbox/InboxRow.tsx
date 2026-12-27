import { ChevronRight } from 'lucide-react'
import type { InboxAction, InboxItem } from '../../../api/inbox.ts'
import {
  formatClock,
  formatInstant,
  toISODate,
  todayISO,
} from '../../../utils/date.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Inbox.module.css'
import { needsDetail, opensSomething } from './items.ts'
import { ACTION_LABELS, KIND_ICONS } from './kinds.ts'
import RequestWarnings from './RequestWarnings.tsx'

type InboxRowProps = {
  item: InboxItem
  busy: boolean
  selected: boolean // aberta ao lado, no computador
  openable: boolean
  onOpen: (item: InboxItem) => void
  onAct: (item: InboxItem, action: InboxAction) => void
}

export default function InboxRow({
  item,
  busy,
  selected,
  openable,
  onOpen,
  onAct,
}: InboxRowProps) {
  const { patient, patients } = useAppContext()
  const owner = patients.find(({ id }) => id === item.patientId)
  const zone = owner?.timeZone
  const happenedAt = new Date(item.happenedAt)
  const isToday = toISODate(happenedAt, zone) === todayISO(zone)
  const support = [
    item.patientId !== patient.id && owner?.name,
    // No histórico o dia é o título do grupo; a linha diz a hora. No
    // computador ela fica à direita.
    !item.pending && !openable && formatClock(happenedAt, zone),
    item.detail,
  ]
    .filter(Boolean)
    .join(', ')
  // Sem destino, só resta marcar como lido.
  const clickable =
    openable || needsDetail(item) || !item.read || opensSomething(item)
  const [primary] = item.actions
  const Icon = KIND_ICONS[item.kind]

  const content = (
    <>
      <span className={styles.title}>
        {item.title}
        {!item.read && !item.pending && (
          <span className={styles.dot} role="img" aria-label="Não lida" />
        )}
      </span>
      <span
        className={
          item.pending && item.kind.startsWith('late_')
            ? styles.late
            : styles.soft
        }
      >
        {support}
      </span>
    </>
  )

  function action() {
    // Com o detalhe aberto ao lado, as ações ficam lá.
    if (openable) {
      return (
        <time className={styles.soft} dateTime={item.happenedAt}>
          {isToday || !item.pending
            ? formatClock(happenedAt, zone)
            : formatInstant(
                item.happenedAt,
                { day: 'numeric', month: 'short' },
                zone,
              )}
        </time>
      )
    }
    if (item.kind === 'emergency') {
      return (
        <a href="tel:192" className={`text-action ${styles.action}`}>
          Ligar 192
        </a>
      )
    }
    // No histórico, "Ver" é a própria linha.
    const label =
      primary && (item.pending || primary !== 'view')
        ? ACTION_LABELS[primary]
        : item.pending && opensSomething(item) && 'Resolver'
    if (!label) {
      return (
        opensSomething(item) && (
          <ChevronRight size={20} aria-hidden className={styles.chevron} />
        )
      )
    }
    return (
      <button
        type="button"
        className={`text-action ${styles.action}`}
        disabled={busy}
        onClick={() => onAct(item, primary ?? 'view')}
      >
        {label}
      </button>
    )
  }

  return (
    <li
      className={styles.row}
      data-alert={item.kind === 'emergency' && item.pending}
      data-selected={selected}
      data-openable={openable}
    >
      {openable && <Icon size={20} aria-hidden className={styles.icon} />}
      {clickable ? (
        <button
          type="button"
          className={styles.body}
          aria-current={selected || undefined}
          onClick={() => onOpen(item)}
        >
          {content}
        </button>
      ) : (
        <div className={styles.body}>{content}</div>
      )}
      {action()}
      {item.requestId && item.pending && (
        <div className={styles.extra}>
          <RequestWarnings requestId={item.requestId} />
        </div>
      )}
      {item.outcome && (
        <p className={`${styles.extra} ${styles.status}`}>{item.outcome}</p>
      )}
    </li>
  )
}
