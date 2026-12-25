import { TriangleAlert } from 'lucide-react'
import { useCallback } from 'react'
import {
  checkRequest,
  getPendingRequests,
  type ShiftWarning,
} from '../../../api/schedule.ts'
import { useLoad } from '../patient/useLoad.ts'
import styles from './Inbox.module.css'

const WARNING_LABELS: Record<ShiftWarning, string> = {
  short_rest: 'Menos de 11 horas de descanso.',
  rotation_without_agreement: '12x36 sem acordo escrito.',
  over_44h: 'Mais de 44 horas na semana.',
  overlap: 'Já há outra pessoa nesse horário.',
}

// Os avisos de jornada de um pedido de "Me prontifico". Não impedem aprovar.
export default function RequestWarnings({ requestId }: { requestId: string }) {
  const load = useCallback(async () => {
    const requests = await getPendingRequests()
    const request = requests.find(({ id }) => id === requestId)
    return request ? checkRequest(request) : []
  }, [requestId])
  const { data, failed } = useLoad(load)

  if (failed) {
    return <p className={styles.soft}>Não deu para ver os avisos de jornada.</p>
  }
  return data?.map((warning) => (
    <p key={warning} className={styles.warning}>
      <TriangleAlert size={16} aria-hidden />
      {WARNING_LABELS[warning]}
    </p>
  ))
}
