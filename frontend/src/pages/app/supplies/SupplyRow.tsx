import { CircleAlert } from 'lucide-react'
import type { Supply } from '../../../api/supplies.ts'
import styles from './Supplies.module.css'
import { whoOf } from './who.ts'

type SupplyRowProps = {
  supply: Supply
  userId: string
  busy: boolean
  selected: boolean // aberto ao lado, ou o que acabou de mudar
  onOpen: () => void
  onAct: () => void // "Eu compro" ou, no item assumido, "Chegou"
}

// Um item que falta: o nome abre o detalhe; ao lado, o próximo passo.
export default function SupplyRow({
  supply,
  userId,
  busy,
  selected,
  onOpen,
  onAct,
}: SupplyRowProps) {
  const { claimedBy, urgent, quantity, unsent } = supply
  const claimed = supply.status === 'claimed'
  const buyer =
    claimed &&
    claimedBy &&
    `${whoOf(claimedBy, userId)} ${claimedBy.id === userId ? 'compra' : 'vai comprar'}`
  const line = [
    urgent && 'Urgente',
    buyer || quantity,
    unsent && 'aguardando envio',
  ]
    .filter(Boolean)
    .join(', ')

  return (
    <li className={styles.row} aria-current={selected || undefined}>
      <button type="button" className={styles.open} onClick={onOpen}>
        <span className={styles.title}>{supply.title}</span>
        {line && (
          <span className={urgent ? styles.urgent : styles.line}>
            {urgent && <CircleAlert size={16} aria-hidden />}
            {line}
          </span>
        )}
      </button>
      <button
        type="button"
        className={`text-action ${styles.action}`}
        disabled={busy}
        onClick={onAct}
      >
        {claimed ? 'Chegou' : 'Eu compro'}
      </button>
    </li>
  )
}
