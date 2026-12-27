import { Phone } from 'lucide-react'
import type { Contact } from '../../../api/plan.ts'
import styles from './EmergencyScreen.module.css'

export default function EmergencyContacts({
  contacts,
}: {
  contacts: Contact[]
}) {
  return (
    <ul className={styles.rows}>
      {contacts.map((contact) => (
        <li key={contact.id}>
          <p>
            <strong>{contact.name}</strong>
            <span>{contact.phone}</span>
          </p>
          <a
            href={`tel:${contact.phone.replace(/[^\d+]/g, '')}`}
            className={styles.phone}
            aria-label={`Ligar para ${contact.name}`}
          >
            <Phone size={20} aria-hidden />
          </a>
        </li>
      ))}
    </ul>
  )
}
