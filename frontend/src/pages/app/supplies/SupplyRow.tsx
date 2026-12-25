import { CircleAlert } from 'lucide-react'
import type { Supply } from '../../../api/supplies.ts'
import styles from './Supplies.module.css'
import { whoOf } from './who.ts'

type SupplyRowProps = {
  supply: Supply
  userId: string
  busy: boolean
  onOpen: () => void
  onAct: () => void // "Eu compro" ou, no item assumido, "Chegou"
}

// Um item que falta: o nome abre o detalhe; ao lado, o próximo passo.
export default function SupplyRow({
  supply,
  userId,
  busy,
  onOpen,
  onAct,
}: SupplyRowProps) {
  const { claimedBy } = supply
  const claimed = supply.status === 'claimed'

  return (
    <li className={styles.row}>
      <button type="button" className={styles.open} onClick={onOpen}>
        <span className={styles.title}>{supply.title}</span>
        {supply.urgent && (
          <span className={styles.urgent}>
            <CircleAlert size={16} aria-hidden />
            Urgente
          </span>
        )}
        {supply.quantity && (
          <span className={styles.line}>{supply.quantity}</span>
        )}
        {claimed && claimedBy && (
          <span className={styles.line}>
            {whoOf(claimedBy, userId)} vai comprar
          </span>
        )}
        {supply.unsent && <span className={styles.line}>aguardando envio</span>}
      </button>
      <button
        type="button"
        className={`button button-secondary ${styles.action}`}
        disabled={busy}
        onClick={onAct}
      >
        {claimed ? 'Chegou' : 'Eu compro'}
      </button>
    </li>
  )
}
