import { useEffect, useEffectEvent, useState } from 'react'
import type { Patient } from '../../../api/care.ts'
import { downloadPatient } from '../../../offline/download.ts'
import { useOutbox, useReconnect } from '../../../offline/useOffline.ts'
import { toISODate } from '../../../utils/date.ts'

// Baixa o que cada paciente precisa ter sem internet: ao abrir o app, ao
// reconectar e quando a fila esvazia (o envio muda o dia guardado). Sem
// alarde: se falhar, vale o que já estava guardado.
export function useOfflineData(patients: Patient[]) {
  const [round, setRound] = useState(0)
  const sent = useOutbox().items.every(({ status }) => status !== 'queued')
  const ids = patients.map(({ id }) => id).join()
  const download = useEffectEvent(() => {
    for (const { id, timeZone } of patients) {
      downloadPatient(id, toISODate(new Date(), timeZone)).catch(() => {})
    }
  })

  useReconnect(() => setRound((current) => current + 1))
  useEffect(() => {
    if (ids && sent) download()
  }, [ids, round, sent])
}
