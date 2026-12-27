import { ChevronRight } from 'lucide-react'
import type { EmergencySheetData } from '../../../api/emergency.ts'
import EmergencyContacts from './EmergencyContacts.tsx'
import styles from './EmergencyScreen.module.css'

type EmergencyRecordProps = EmergencySheetData & { withContacts: boolean }

// A ficha de emergência: o que se diz ao socorro e quem chamar.
export default function EmergencyRecord({
  allergies,
  medications,
  contacts,
  withContacts,
}: EmergencyRecordProps) {
  return (
    <details className={`card ${styles.record}`}>
      <summary>
        {withContacts ? 'Alergias, remédios e contatos' : 'Alergias e remédios'}
        <ChevronRight size={20} aria-hidden />
      </summary>
      <h3>Alergias</h3>
      <p>{allergies.join(', ') || 'Nenhuma cadastrada'}</p>
      <h3>Remédios</h3>
      <p>{medications.join(', ') || 'Nenhum cadastrado'}</p>
      {withContacts && (
        <>
          <h3>Contatos</h3>
          <EmergencyContacts contacts={contacts} />
        </>
      )}
    </details>
  )
}
