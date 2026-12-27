import { useState } from 'react'
import { isSkipped, type RecordDraft } from '../../../api/records.ts'
import type { QueuedAudio, QueuedEnd } from '../../../api/unsentShifts.ts'
import Sheet from '../../../components/Sheet.tsx'
import {
  dropItems,
  isStuck,
  type OutboxItem,
  putItem,
} from '../../../offline/outbox.ts'
import { flush } from '../../../offline/sender.ts'
import { formatMoment } from '../../../utils/date.ts'
import dialogStyles from '../plan/DialogForm.module.css'
import AudioPlayer from '../handoff/AudioPlayer.tsx'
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
  if (kind === 'shift' && operation) {
    const { handoff } = payload as QueuedEnd
    const reasons = handoff.decisions?.map(({ reason }) => reason) ?? []
    return [handoff.summary, handoff.note, ...reasons, when]
      .filter(Boolean)
      .join(' · ')
  }
  if (kind !== 'record') return when
  const draft = payload as RecordDraft
  const what = isSkipped(draft)
    ? `Não feito · ${draft.reason}`
    : describeData(draft.data)
  return [what, when].filter(Boolean).join(' · ')
}

type RejectedSheetProps = { item?: OutboxItem; onClose: () => void }

// O envio que o servidor não aceitou, ou falha em processar: o motivo, o que
// foi registrado, tentar de novo ou descartar (spec 15). Em `conflict`, repetir
// daria na mesma recusa:
// resta corrigir ou descartar.
export default function RejectedSheet({ item, onClose }: RejectedSheetProps) {
  const [discarding, setDiscarding] = useState(false)
  const conflict = item?.rejection?.code === 'conflict'
  const stuck = item !== undefined && isStuck(item)
  const discardWarning =
    item?.kind === 'emergency'
      ? 'A família não foi avisada. Ligue para alguém antes de descartar.'
      : item?.operation === 'delete' && item.kind === 'audio'
        ? 'Descartar a exclusão deixa o áudio na passagem.'
        : stuck
          ? 'Descartar apaga do aparelho o que o servidor não confirmou.'
          : 'Descartar apaga este registro do aparelho. Ele não foi gravado.'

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
      eyebrow={stuck ? 'Envio com problema' : 'Envio não aceito'}
      title={item?.title ?? ''}
      onClose={close}
    >
      {item && (
        <div className={dialogStyles.dialog}>
          <p className={dialogStyles.text}>
            {stuck
              ? 'O servidor está falhando neste envio. O app continua tentando.'
              : item.rejection?.message}
          </p>
          <div className={styles.kept}>
            <p className="label">O que você registrou</p>
            <p>{summary(item)}</p>
            {item.kind === 'audio' && !item.operation && (
              <ul className={styles.unsent}>
                <AudioPlayer
                  {...(item.payload as QueuedAudio)}
                  label="áudio não enviado"
                  load={async () => (item.payload as QueuedAudio).blob}
                />
              </ul>
            )}
          </div>
          {item.kind === 'record' && conflict && (
            <RecordConflict key={item.id} item={item} onFixed={close} />
          )}
          {discarding && <p role="alert">{discardWarning}</p>}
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
