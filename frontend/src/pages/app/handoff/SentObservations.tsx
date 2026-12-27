import { downloadAudio, type Handoff } from '../../../api/handoff.ts'
import { useAppContext } from '../useAppContext.ts'
import styles from './Audio.module.css'
import AudioPlayer from './AudioPlayer.tsx'
import NoteItem from './NoteItem.tsx'
import { inOrder } from './observations.ts'

// Os áudios e as observações de uma passagem enviada.
export default function SentObservations({
  handoff: { audios = [], notes = [] },
}: {
  handoff: Handoff
}) {
  const { patient } = useAppContext()
  if (audios.length + notes.length === 0) return null

  return (
    <ul className={styles.list}>
      {inOrder(audios, notes).map((item) =>
        'note' in item ? (
          <NoteItem key={item.id} note={item.note} />
        ) : (
          <AudioPlayer
            key={item.id}
            label={`áudio ${item.number}`}
            seconds={item.audio.seconds}
            createdAt={item.createdAt}
            load={() => downloadAudio(patient.id, item.id)}
          />
        ),
      )}
    </ul>
  )
}
