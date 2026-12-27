import { ChevronRight, Clock, MessageCircle, TriangleAlert } from 'lucide-react'
import { isStuck, type OutboxItem } from '../../../offline/outbox.ts'
import { formatMoment } from '../../../utils/date.ts'
import { KINDS } from './kinds.ts'
import styles from './Sync.module.css'

type OutboxRowProps = {
  item: OutboxItem
  patientName: string
  onOpen: () => void
}

const warning = (
  <TriangleAlert size={22} aria-hidden className={styles.warning} />
)

function state(item: OutboxItem) {
  const { status, rejection } = item
  if (isStuck(item)) {
    return { icon: warning, text: 'O servidor está falhando. Toque para ver.' }
  }
  if (status === 'rejected') {
    return {
      icon: warning,
      text: `Não aceito: ${rejection?.message}`,
    }
  }
  if (status === 'awaitingConfirmation') {
    return {
      icon: <MessageCircle size={22} aria-hidden />,
      text: 'Abra o Assistente para decidir se ainda envia',
    }
  }
  return { icon: <Clock size={22} aria-hidden />, text: 'Aguardando envio' }
}

// Tipo, título, hora do fato e estado; só o que tem problema abre.
export default function OutboxRow({
  item,
  patientName,
  onOpen,
}: OutboxRowProps) {
  const { icon, text } = state(item)
  const body = (
    <>
      {icon}
      <span className={styles.text}>
        <span className={styles.title}>{item.title}</span>
        <span className={styles.line}>
          {[KINDS[item.kind], patientName, formatMoment(item.occurredAt)]
            .filter(Boolean)
            .join(' · ')}
        </span>
        <span className={styles.line}>{text}</span>
      </span>
    </>
  )

  return (
    <li>
      {item.status === 'rejected' || isStuck(item) ? (
        <button type="button" className={styles.row} onClick={onOpen}>
          {body}
          <ChevronRight size={22} aria-hidden />
        </button>
      ) : (
        <div className={styles.row}>{body}</div>
      )}
    </li>
  )
}
