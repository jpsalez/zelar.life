import { firstName, type User } from '../../../api/auth.ts'
import type { Patient } from '../../../api/care.ts'
import EmergencyButton from './EmergencyButton.tsx'
import EmergencyConfirm from './EmergencyConfirm.tsx'
import EmergencyScreen from './EmergencyScreen.tsx'
import styles from './HeldEmergency.module.css'
import { useEmergency } from './useEmergency.ts'

type HeldEmergencyProps = { patient: Patient; user: User }

// A emergência de um paciente fora da casca do app: enquanto a conta espera a
// confirmação do e-mail, pedir socorro (e ver quem pediu) continua valendo.
export default function HeldEmergency({ patient, user }: HeldEmergencyProps) {
  const emergency = useEmergency(patient.id)

  return (
    <div className={styles.row}>
      <p>{patient.name}</p>
      <EmergencyButton onClick={emergency.open} />
      <EmergencyConfirm
        open={emergency.confirming}
        pending={emergency.trigger.pending}
        failed={emergency.trigger.error !== ''}
        onConfirm={() => emergency.trigger.run(firstName(user))}
        onCancel={emergency.cancel}
      />
      <EmergencyScreen patientName={patient.name} state={emergency} />
    </div>
  )
}
