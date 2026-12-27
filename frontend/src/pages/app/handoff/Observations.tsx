import { Mic, Square } from 'lucide-react'
import { useState } from 'react'
import {
  deleteNote,
  downloadAudio,
  type Handoff,
  type HandoffAudio,
} from '../../../api/handoff.ts'
import { errorMessage } from '../../../api/http.ts'
import {
  keepAudio,
  type QueuedAudio,
  removeAudio,
} from '../../../api/unsentShifts.ts'
import InlineNotice from '../../../components/InlineNotice.tsx'
import {
  formatDuration,
  MAX_DURATION,
  useRecorder,
} from '../../../hooks/useRecorder.ts'
import { type OutboxItem, putItem } from '../../../offline/outbox.ts'
import { flush } from '../../../offline/sender.ts'
import { useOnline, useOutbox } from '../../../offline/useOffline.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Audio.module.css'
import AudioPlayer from './AudioPlayer.tsx'
import NoteItem from './NoteItem.tsx'
import { inOrder } from './observations.ts'

const MAX_AUDIOS = 5

type ObservationsProps = {
  shiftId: string
  draft: Handoff // o que o servidor já tem
  onChanged: () => Promise<unknown>
}

type ShownAudio = HandoffAudio & { queued?: OutboxItem }

// Os áudios e os textos de quem entrega: gravar, ouvir, excluir e reenviar.
export default function Observations({
  shiftId,
  draft: { audios: saved = [], notes = [] },
  onChanged,
}: ObservationsProps) {
  const { patient } = useAppContext()
  const online = useOnline()
  const [failure, setFailure] = useState('')
  const queued = useOutbox().items.filter(
    (item) =>
      item.kind === 'audio' &&
      (item.payload as QueuedAudio).shiftId === shiftId,
  )
  const removing = queued.filter((item) => item.operation === 'delete')
  const audios: ShownAudio[] = [
    ...saved.filter(({ id }) => !queued.some((item) => item.id === id)),
    ...queued
      .filter((item) => !item.operation)
      .map((item) => ({
        ...(item.payload as QueuedAudio),
        id: item.id,
        queued: item,
      })),
  ]
  const { recording, seconds, error, start, stop } = useRecorder(
    (blob, length) => {
      setFailure('')
      keepAudio(patient.id, shiftId, blob, length).catch((caught) =>
        setFailure(errorMessage(caught)),
      )
    },
    { keepOnUnmount: true },
  )

  async function retry(item: OutboxItem) {
    await putItem({ ...item, status: 'queued', rejection: undefined })
    void flush()
  }

  return (
    <>
      {audios.length + notes.length > 0 && (
        <ul className={styles.list}>
          {inOrder(audios, notes).map((item) => {
            if ('note' in item) {
              return (
                <NoteItem
                  key={item.id}
                  note={item.note}
                  onDelete={async () => {
                    await deleteNote(patient.id, shiftId, item.id)
                    await onChanged()
                  }}
                />
              )
            }
            const { audio } = item
            const waiting = audio.queued
            return (
              <AudioPlayer
                key={audio.id}
                label={`áudio ${item.number}`}
                seconds={audio.seconds}
                createdAt={audio.createdAt}
                load={async () =>
                  waiting
                    ? (waiting.payload as QueuedAudio).blob
                    : downloadAudio(patient.id, audio.id)
                }
                onDelete={() => removeAudio(patient.id, shiftId, audio.id)}
              >
                {waiting?.status === 'queued' && (
                  <p role="status" className={styles.row}>
                    {online
                      ? 'Enviando…'
                      : 'Será enviado quando houver internet.'}
                  </p>
                )}
                {waiting?.status === 'rejected' && (
                  <div className={styles.row}>
                    <p role="alert">
                      Não foi enviado. {waiting.rejection?.message}
                    </p>
                    <button
                      type="button"
                      className="text-action"
                      onClick={() => retry(waiting)}
                    >
                      Tentar de novo
                    </button>
                  </div>
                )}
              </AudioPlayer>
            )
          })}
        </ul>
      )}
      {removing.map((item) =>
        item.status === 'rejected' ? (
          <div key={item.id} className={styles.row}>
            <p role="alert">
              O áudio não foi excluído. {item.rejection?.message}
            </p>
            <button
              type="button"
              className="text-action"
              onClick={() => retry(item)}
            >
              Tentar de novo
            </button>
          </div>
        ) : (
          <p key={item.id} role="status" className={styles.row}>
            {online
              ? 'Excluindo o áudio…'
              : 'O áudio será excluído quando houver internet.'}
          </p>
        ),
      )}
      {recording ? (
        <div className={styles.recording}>
          <p>
            <span className={styles.dot} aria-hidden />
            <span role="status">Gravando</span> {formatDuration(seconds)} /{' '}
            {MAX_DURATION}
          </p>
          <button type="button" className="button" onClick={stop}>
            <Square size={16} aria-hidden />
            Parar
          </button>
        </div>
      ) : audios.length < MAX_AUDIOS ? (
        <button
          type="button"
          className={`text-action ${styles.record}`}
          onClick={start}
        >
          <Mic size={18} aria-hidden />
          Gravar áudio
        </button>
      ) : (
        <InlineNotice message="São até 5 áudios por turno." />
      )}
      <InlineNotice message={failure || error} />
    </>
  )
}
