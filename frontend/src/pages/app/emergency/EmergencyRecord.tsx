import { Phone } from 'lucide-react'
import type { EmergencySheetData } from '../../../api/emergency.ts'
import styles from './EmergencyScreen.module.css'

// A ficha de emergência: o que se diz ao socorro e quem chamar.
export default function EmergencyRecord({
  allergies,
  medications,
  contacts,
}: EmergencySheetData) {
  return (
    <details className={styles.record}>
      <summary>Ficha de emergência</summary>
      <h3>Alergias</h3>
      <p>{allergies.join(', ') || 'Nenhuma cadastrada'}</p>
      <h3>Remédios</h3>
      <p>{medications.join(', ') || 'Nenhum cadastrado'}</p>
      <h3>Contatos</h3>
      <ul>
        {contacts.map((contact) => (
          <li key={contact.id}>
            <span>
              <strong>{contact.name}</strong>
              <br />
              {contact.phone}
            </span>
            <a
              href={`tel:${contact.phone.replace(/[^\d+]/g, '')}`}
              className={styles.outline}
              aria-label={`Ligar para ${contact.name}`}
            >
              <Phone size={20} aria-hidden />
              Ligar
            </a>
          </li>
        ))}
      </ul>
    </details>
  )
}
