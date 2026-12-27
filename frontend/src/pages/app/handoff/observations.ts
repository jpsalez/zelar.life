import type { HandoffAudio, HandoffNote } from '../../../api/handoff.ts'

const byTime = (a: { createdAt: string }, b: { createdAt: string }) =>
  Date.parse(a.createdAt) - Date.parse(b.createdAt)

// Áudios e textos numa lista só, na ordem em que foram feitos.
export const inOrder = <Audio extends HandoffAudio>(
  audios: Audio[],
  notes: HandoffNote[],
) =>
  [
    ...[...audios]
      .sort(byTime)
      .map((audio, index) => ({ ...audio, audio, number: index + 1 })),
    ...notes.map((note) => ({ ...note, note })),
  ].sort(byTime)
