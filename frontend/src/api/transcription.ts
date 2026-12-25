import { api } from './http.ts'

// O áudio não é guardado.
export async function transcribeAudio(patientId: string, audio: Blob) {
  const form = new FormData()
  form.set('audio', audio)
  const { text } = await api<{ text: string }>(
    `/patients/${patientId}/transcriptions`,
    { method: 'POST', body: form },
  )
  return text
}
