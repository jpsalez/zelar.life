import { firstName } from '../../../api/auth.ts'
import { confirmHandoffRead, type Handoff } from '../../../api/handoff.ts'
import FormError from '../../../components/FormError.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { formatMoment } from '../../../utils/date.ts'
import patientStyles from '../patient/Patient.module.css'
import TalkButton from '../assistant/TalkButton.tsx'
import { useAppContext } from '../useAppContext.ts'
import styles from './Handoff.module.css'
import HandoffContent from './HandoffContent.tsx'

type ReceiveHandoffProps = { handoff: Handoff; onRead: () => Promise<unknown> }

export default function ReceiveHandoff({
  handoff,
  onRead,
}: ReceiveHandoffProps) {
  const { patient, user } = useAppContext()
  const confirm = useAction(async () => {
    await confirmHandoffRead(patient.id, handoff.id)
    await onRead()
  })

  return (
    <>
      <div>
        <h2 className={styles.heading}>Sua vez, {firstName(user)}.</h2>
        <p className={patientStyles.soft}>
          De {handoff.from}, {formatMoment(handoff.shiftEnd)}
        </p>
      </div>
      <HandoffContent handoff={handoff} received />
      <FormError message={confirm.error} />
      <div className={styles.primaryBar}>
        <button
          type="button"
          className={`button ${styles.primary}`}
          disabled={confirm.pending}
          onClick={confirm.run}
        >
          Li e assumo o turno
        </button>
        <TalkButton place="bar" />
      </div>
    </>
  )
}
