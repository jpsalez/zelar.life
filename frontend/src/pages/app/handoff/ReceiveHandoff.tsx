import { confirmHandoffRead, type Handoff } from '../../../api/handoff.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { formatMoment } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import { useAppContext } from '../useAppContext.ts'
import HandoffContent from './HandoffContent.tsx'

type ReceiveHandoffProps = { handoff: Handoff; onRead: () => Promise<unknown> }

export default function ReceiveHandoff({
  handoff,
  onRead,
}: ReceiveHandoffProps) {
  const { patient } = useAppContext()
  const confirm = useAction(async () => {
    await confirmHandoffRead(patient.id, handoff.id)
    await onRead()
  })

  return (
    <>
      <p className={patientStyles.soft}>
        De {handoff.from}, {formatMoment(handoff.shiftEnd)}
      </p>
      <HandoffContent handoff={handoff} />
      <FormError message={confirm.error} />
      <button
        type="button"
        className="button"
        disabled={confirm.pending}
        onClick={confirm.run}
      >
        Li e assumo o turno
      </button>
    </>
  )
}
