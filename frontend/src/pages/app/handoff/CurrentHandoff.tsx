import { useCallback } from 'react'
import { getHandoffToReceive, type Handoff } from '../../../api/handoff.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import { useOnline } from '../../../offline/useOffline.ts'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import { useAppContext } from '../useAppContext.ts'
import DeliverHandoff from './DeliverHandoff.tsx'
import styles from './Handoff.module.css'
import HandoffContent from './HandoffContent.tsx'
import ReceiveHandoff from './ReceiveHandoff.tsx'

type CurrentHandoffProps = {
  onSent: (handoff: Handoff | null, note: string, queuedAt?: string) => void
}

// Em turno: primeiro ler a que chegou, depois entregar a própria.
export default function CurrentHandoff({ onSent }: CurrentHandoffProps) {
  const { patient } = useAppContext()
  const load = useCallback(
    () => getHandoffToReceive(patient.id).then((handoff) => ({ handoff })),
    [patient.id],
  )
  const { data, failed, reload } = useLoad(load)
  const online = useOnline()

  // Sem rede e sem cópia, entrega-se assim mesmo.
  if (failed && online) {
    return (
      <StatusMessage
        kind="error"
        message="Não consegui carregar a passagem."
        onRetry={reload}
      />
    )
  }
  if (!data && !failed) {
    return <StatusMessage kind="loading" message="Carregando a passagem…" />
  }

  const handoff = data?.handoff
  // "Li e assumo" precisa de rede: sem ela, a recebida fica à mão e não trava.
  if (handoff && !handoff.readAt && online) {
    return <ReceiveHandoff handoff={handoff} onRead={reload} />
  }
  return (
    <div className={`${styles.stack} ${styles.document}`}>
      {handoff && !handoff.readAt && (
        <details className="card">
          <summary>Passagem recebida de {handoff.from}</summary>
          <HandoffContent handoff={handoff} received />
        </details>
      )}
      {data && !handoff && (
        <p className={patientStyles.soft}>
          Primeiro turno: ainda não há passagem para ler.
        </p>
      )}
      <DeliverHandoff onSent={onSent} />
    </div>
  )
}
