import { useState } from 'react'
import type { InboxAction, InboxItem } from '../../../api/inbox.ts'
import Sheet from '../../../components/Sheet.tsx'
import { formatMoment } from '../../../utils/date.ts'
import dialogStyles from '../plan/DialogForm.module.css'
import { useAppContext } from '../useAppContext.ts'
import styles from './Inbox.module.css'
import { ACTION_LABELS, KIND_ICONS } from './kinds.ts'
import { opensSomething } from './items.ts'
import RequestWarnings from './RequestWarnings.tsx'

type InboxRowProps = {
  item: InboxItem
  busy: boolean
  onOpen: (item: InboxItem) => void
  onAct: (item: InboxItem, action: InboxAction) => void
}

export default function InboxRow({ item, busy, onOpen, onAct }: InboxRowProps) {
  const { patients } = useAppContext()
  const [declining, setDeclining] = useState(false)
  const patient = patients.find(({ id }) => id === item.patientId)
  const Icon = KIND_ICONS[item.kind]
  const isEmergency = item.kind === 'emergency'
  // Sem destino, só resta marcar como lido.
  const clickable = !item.read || opensSomething(item)
  // Só nestes o "Não posso" pode encerrar a série.
  const mayEndSeries =
    item.kind === 'shift_assigned' || item.kind === 'shift_changed'

  function choose(action: InboxAction) {
    if (action === 'view' || action === 'reply') return onOpen(item)
    // Desistir de um plantão pede uma confirmação curta.
    if (action === 'decline_shift') return setDeclining(true)
    onAct(item, action)
  }

  const content = (
    <>
      <Icon size={22} aria-hidden />
      <span className={styles.text}>
        <span className={item.read ? '' : styles.unread}>{item.title}</span>
        <span>{item.detail}</span>
        <span className={styles.soft}>
          {patient?.name} · {formatMoment(item.happenedAt, patient?.timeZone)}
        </span>
      </span>
      {!item.read && <span className={styles.dot} aria-label="Não lida" />}
    </>
  )

  return (
    <li className={styles.row} data-alert={isEmergency && item.pending}>
      {clickable ? (
        <button
          type="button"
          className={styles.body}
          onClick={() => onOpen(item)}
        >
          {content}
        </button>
      ) : (
        <div className={styles.body}>{content}</div>
      )}
      {item.requestId && item.pending && (
        <RequestWarnings requestId={item.requestId} />
      )}
      {item.outcome && <p className={styles.status}>{item.outcome}</p>}
      {(item.actions.length > 0 || isEmergency) && (
        <div className={styles.actions}>
          {isEmergency && (
            <a href="tel:192" className="button">
              Ligar 192
            </a>
          )}
          {item.actions.map((action, index) => (
            <button
              key={action}
              type="button"
              className={`button ${index > 0 || isEmergency ? 'button-secondary' : ''}`}
              disabled={busy}
              onClick={() => choose(action)}
            >
              {ACTION_LABELS[action]}
            </button>
          ))}
        </div>
      )}
      <Sheet
        open={declining}
        size="dialog"
        title="Avisar que não pode?"
        onClose={() => setDeclining(false)}
      >
        <div className={dialogStyles.dialog}>
          <p className={dialogStyles.text}>
            {item.detail}. O horário fica sem ninguém
            {mayEndSeries && ' e, se o turno se repete, a série é encerrada'}.
          </p>
          <div className={dialogStyles.actions}>
            <button
              type="button"
              className="button button-secondary"
              onClick={() => setDeclining(false)}
            >
              Voltar
            </button>
            <button
              type="button"
              className="button"
              onClick={() => {
                setDeclining(false)
                onAct(item, 'decline_shift')
              }}
            >
              Não posso
            </button>
          </div>
        </div>
      </Sheet>
    </li>
  )
}
