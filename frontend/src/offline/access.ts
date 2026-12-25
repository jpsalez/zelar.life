import { isOwned } from './db.ts'
import { dropItems, getOutbox, setNotice, whenLoaded } from './outbox.ts'
import {
  forgetOwnReads,
  forgetPatientReads,
  storedPatientIds,
} from './reads.ts'
import { flush } from './sender.ts'

// Quem perdeu o acesso não guarda mais nada do paciente (contrato 10.7). A fila
// sai antes: o servidor aceita o que foi lançado antes da remoção.
export async function forgetLostPatients(currentIds: string[]) {
  if (!(await isOwned())) return
  await whenLoaded()
  const stored = [
    ...(await storedPatientIds()),
    ...getOutbox().items.map(({ patientId }) => patientId),
  ]
  const lost = new Set(stored.filter((id) => !currentIds.includes(id)))
  if (lost.size === 0) return

  const sent = await flush()
  await Promise.all([...lost].map(forgetPatientReads))
  await forgetOwnReads()
  // O que não chegou a ser tentado espera a próxima vez.
  const gone = getOutbox().items.filter(
    ({ patientId, status }) =>
      lost.has(patientId) && (sent || status !== 'queued'),
  )
  await dropItems(gone)
  const refused = gone.filter(({ status }) => status === 'rejected').length
  setNotice(
    [
      'Você não tem mais acesso a um paciente. Os dados dele foram apagados deste aparelho.',
      refused > 0 && `Não aceitos por terem sido feitos depois: ${refused}.`,
    ]
      .filter(Boolean)
      .join(' '),
  )
}
