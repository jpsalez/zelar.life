import { useCallback, useState } from 'react'
import {
  type CareRecord,
  getRecord,
  isSkipped,
  type RecordDraft,
} from '../../../api/records.ts'
import Sheet from '../../../components/Sheet.tsx'
import { dropItems, type OutboxItem, putItem } from '../../../offline/outbox.ts'
import { flush } from '../../../offline/sender.ts'
import { formatMoment } from '../../../utils/date.ts'
import { useLoad } from '../patient/useLoad.ts'
import dialogStyles from '../plan/DialogForm.module.css'
import RecordDetails from '../records/RecordDetails.tsx'
import { describeData } from '../records/recordData.ts'
import styles from './Sync.module.css'

// O que a pessoa lançou, nas palavras da tela de registro.
function summary({ kind, payload, occurredAt }: OutboxItem) {
  const when = formatMoment(occurredAt)
  if (kind !== 'record') return when
  const draft = payload as RecordDraft
  const what = isSkipped(draft)
    ? `Não feito · ${draft.reason}`
    : describeData(draft.data)
  return [what, when].filter(Boolean).join(' · ')
}

// Com `conflict`, o que o servidor guardou com o mesmo id.
function ServerRecord({ item }: { item: OutboxItem }) {
  const load = useCallback(
    () => getRecord(item.patientId, item.id),
    [item.patientId, item.id],
  )
  const { data } = useLoad<CareRecord>(load)
  if (!data) return null

  return (
    <div className={styles.kept}>
      <p className="label">O que ficou gravado</p>
      <RecordDetails record={data} />
    </div>
  )
}

type RejectedSheetProps = { item?: OutboxItem; onClose: () => void }

// O envio que o servidor não aceitou: o motivo, o que foi registrado, tentar
// de novo ou descartar (spec 15).
export default function RejectedSheet({ item, onClose }: RejectedSheetProps) {
  const [discarding, setDiscarding] = useState(false)

  function close() {
    setDiscarding(false)
    onClose()
  }

  async function retry(rejected: OutboxItem) {
    await putItem({ ...rejected, status: 'queued', rejection: undefined })
    void flush()
    close()
  }

  async function discard(rejected: OutboxItem) {
    await dropItems([rejected])
    close()
  }

  return (
    <Sheet
      open={item !== undefined}
      eyebrow="Envio não aceito"
      title={item?.title ?? ''}
      onClose={close}
    >
      {item && (
        <div className={dialogStyles.dialog}>
          <p className={dialogStyles.text}>{item.rejection?.message}</p>
          <div className={styles.kept}>
            <p className="label">O que você registrou</p>
            <p>{summary(item)}</p>
          </div>
          {item.kind === 'record' && item.rejection?.code === 'conflict' && (
            <ServerRecord key={item.id} item={item} />
          )}
          {discarding && (
            <p role="alert">
              Descartar apaga este registro do aparelho. Ele não foi gravado.
            </p>
          )}
          <div className={dialogStyles.actions}>
            <button
              type="button"
              className="button button-secondary"
              onClick={() =>
                discarding ? void discard(item) : setDiscarding(true)
              }
            >
              {discarding ? 'Descartar mesmo' : 'Descartar'}
            </button>
            <button
              type="button"
              className="button"
              onClick={() => (discarding ? setDiscarding(false) : retry(item))}
            >
              {discarding ? 'Voltar' : 'Tentar de novo'}
            </button>
          </div>
        </div>
      )}
    </Sheet>
  )
}
