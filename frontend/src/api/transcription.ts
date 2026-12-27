import { api } from './http.ts'

// O áudio não é guardado. A duração deixa a transcrição mais rápida.
export async function transcribeAudio(
  patientId: string,
  audio: Blob,
  seconds: number,
) {
  const form = new FormData()
  form.set('audio', audio)
  form.set('seconds', String(seconds))
  const { text } = await api<{ text: string }>(
    `/patients/${patientId}/transcriptions`,
    { method: 'POST', body: form },
  )
  return text
}
