import { useState } from 'react'
import { isSkipped, type RecordDraft } from '../../../api/records.ts'
import Sheet from '../../../components/Sheet.tsx'
import { dropItems, type OutboxItem, putItem } from '../../../offline/outbox.ts'
import { flush } from '../../../offline/sender.ts'
import { formatMoment } from '../../../utils/date.ts'
import dialogStyles from '../plan/DialogForm.module.css'
import { describeData } from '../records/recordData.ts'
import RecordConflict from './RecordConflict.tsx'
import styles from './Sync.module.css'

// O que a pessoa lançou, nas palavras da tela de registro.
function summary({ kind, operation, payload, occurredAt }: OutboxItem) {
  const when = formatMoment(occurredAt)
  if (kind === 'supply') {
    const { action } = payload as { action?: 'claim' | 'complete' }
    const step = action === 'claim' ? 'Eu compro' : 'Chegou'
    return `${operation ? step : 'Item novo'} · ${when}`
  }
  if (kind !== 'record') return when
  const draft = payload as RecordDraft
  const what = isSkipped(draft)
    ? `Não feito · ${draft.reason}`
    : describeData(draft.data)
  return [what, when].filter(Boolean).join(' · ')
}

type RejectedSheetProps = { item?: OutboxItem; onClose: () => void }

// O envio que o servidor não aceitou: o motivo, o que foi registrado, tentar
// de novo ou descartar (spec 15). Em `conflict`, repetir daria na mesma recusa:
// resta corrigir ou descartar.
export default function RejectedSheet({ item, onClose }: RejectedSheetProps) {
  const [discarding, setDiscarding] = useState(false)
  const conflict = item?.rejection?.code === 'conflict'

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
          {item.kind === 'record' && conflict && (
            <RecordConflict key={item.id} item={item} onFixed={close} />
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
            {(discarding || !conflict) && (
              <button
                type="button"
                className="button"
                onClick={() =>
                  discarding ? setDiscarding(false) : retry(item)
                }
              >
                {discarding ? 'Voltar' : 'Tentar de novo'}
              </button>
            )}
          </div>
        </div>
      )}
    </Sheet>
  )
}
