import { useState } from 'react'
import { NEEDS_INTERNET, UNREACHABLE } from '../../../api/transport.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { isStuck, keyOf } from '../../../offline/outbox.ts'
import { flush } from '../../../offline/sender.ts'
import { useOutbox } from '../../../offline/useOffline.ts'
import patientStyles from '../patient/Patient.module.css'
import { useAppContext } from '../useAppContext.ts'
import OutboxRow from './OutboxRow.tsx'
import RejectedSheet from './RejectedSheet.tsx'
import styles from './Sync.module.css'

// A caixa de saída (spec 15): o que nasceu no aparelho e ainda não chegou ao
// servidor, de todos os pacientes da pessoa.
export default function OutboxPage() {
  const { patients } = useAppContext()
  const { items, sending, syncedAt } = useOutbox()
  const [openKey, setOpenKey] = useState<string | null>(null)
  const [failure, setFailure] = useState('')
  const nameOf = (patientId: string) =>
    patients.find(({ id }) => id === patientId)?.name ?? ''

  async function sendNow() {
    setFailure('')
    if (await flush()) return
    setFailure(navigator.onLine ? UNREACHABLE : NEEDS_INTERNET)
  }

  return (
    <div className={`${patientStyles.page} ${patientStyles.centered}`}>
      <header className={patientStyles.head}>
        <h1>Envios</h1>
      </header>
      {items.length === 0 ? (
        <StatusMessage kind="empty" message="Tudo enviado." />
      ) : (
        <>
          <div className={styles.top}>
            <p role="status">
              {sending
                ? 'Enviando…'
                : failure || (syncedAt && `Atualizado às ${syncedAt}`)}
            </p>
            <button
              type="button"
              className="button button-secondary"
              disabled={sending}
              onClick={sendNow}
            >
              Enviar agora
            </button>
          </div>
          <ul className={styles.rows}>
            {items.map((item) => (
              <OutboxRow
                key={keyOf(item)}
                item={item}
                patientName={nameOf(item.patientId)}
                onOpen={() => setOpenKey(keyOf(item))}
              />
            ))}
          </ul>
        </>
      )}
      <RejectedSheet
        item={items.find(
          (item) =>
            keyOf(item) === openKey &&
            (item.status === 'rejected' || isStuck(item)),
        )}
        onClose={() => setOpenKey(null)}
      />
    </div>
  )
}
