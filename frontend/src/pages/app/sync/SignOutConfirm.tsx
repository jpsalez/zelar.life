import Sheet from '../../../components/Sheet.tsx'
import { keyOf, type OutboxItem } from '../../../offline/outbox.ts'
import { formatMoment } from '../../../utils/date.ts'
import dialogStyles from '../plan/DialogForm.module.css'
import { KINDS } from './kinds.ts'
import styles from './Sync.module.css'

type SignOutConfirmProps = {
  open: boolean
  unsent: OutboxItem[]
  onStay: () => void
  onLeave: () => void
}

// Sair apaga o que está no aparelho: com envios pendentes, confirma (spec 15).
export default function SignOutConfirm({
  open,
  unsent,
  onStay,
  onLeave,
}: SignOutConfirmProps) {
  const total = unsent.length

  return (
    <Sheet open={open} size="dialog" title="Sair da conta?" onClose={onStay}>
      <div className={dialogStyles.dialog}>
        <p className={dialogStyles.text}>
          {total === 1
            ? 'Há 1 registro não enviado. Sair apaga esse registro.'
            : `Há ${total} registros não enviados. Sair apaga esses registros.`}
        </p>
        <ul className={styles.unsent}>
          {unsent.map((item) => (
            <li key={keyOf(item)}>
              {item.title}
              <small>
                {KINDS[item.kind]} · {formatMoment(item.occurredAt)}
              </small>
            </li>
          ))}
        </ul>
        <div className={dialogStyles.actions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={onLeave}
          >
            Sair e apagar
          </button>
          <button type="button" className="button" onClick={onStay}>
            Ficar
          </button>
        </div>
      </div>
    </Sheet>
  )
}
