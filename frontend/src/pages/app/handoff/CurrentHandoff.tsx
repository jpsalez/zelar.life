import { useCallback } from 'react'
import { getHandoffToReceive, type Handoff } from '../../../api/handoff.ts'
import StatusMessage from '../../../components/StatusMessage.tsx'
import patientStyles from '../patient/Patient.module.css'
import { useLoad } from '../patient/useLoad.ts'
import { useAppContext } from '../useAppContext.ts'
import DeliverHandoff from './DeliverHandoff.tsx'
import ReceiveHandoff from './ReceiveHandoff.tsx'

type CurrentHandoffProps = {
  onSent: (handoff: Handoff | null, note: string) => void
}

// Em turno: primeiro ler a que chegou, depois entregar a própria.
export default function CurrentHandoff({ onSent }: CurrentHandoffProps) {
  const { patient } = useAppContext()
  const load = useCallback(
    () => getHandoffToReceive(patient.id).then((handoff) => ({ handoff })),
    [patient.id],
  )
  const { data, failed, reload } = useLoad(load)

  if (failed) {
    return (
      <StatusMessage
        kind="error"
        message="Não consegui carregar a passagem."
        onRetry={reload}
      />
    )
  }
  if (!data) {
    return <StatusMessage kind="loading" message="Carregando a passagem…" />
  }

  const { handoff } = data
  if (handoff && !handoff.readAt) {
    return <ReceiveHandoff handoff={handoff} onRead={reload} />
  }
  return (
    <>
      {!handoff && (
        <p className={patientStyles.soft}>
          Primeiro turno: ainda não há passagem para ler.
        </p>
      )}
      <DeliverHandoff onSent={onSent} />
    </>
  )
}
