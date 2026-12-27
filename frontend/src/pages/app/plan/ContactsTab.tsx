import { Phone } from 'lucide-react'
import type { Contact } from '../../../api/plan.ts'
import PlanSection from './PlanSection.tsx'
import styles from './PlanText.module.css'

const GROUPS: { kind: Contact['kind']; title: string }[] = [
  { kind: 'family', title: 'Família' },
  { kind: 'doctor', title: 'Médicos' },
  { kind: 'emergency', title: 'Emergência' },
  { kind: 'health_plan', title: 'Plano de saúde' },
  { kind: 'pharmacy', title: 'Farmácia' },
]

export default function ContactsTab({ contacts }: { contacts: Contact[] }) {
  return GROUPS.map(({ kind, title }) => {
    const items = contacts.filter((contact) => contact.kind === kind)
    return (
      items.length > 0 && (
        <PlanSection key={kind} title={title}>
          {items.map((contact) => (
            <li key={contact.id} className={styles.item}>
              <div>
                <p className={styles.title}>{contact.name}</p>
                <p className={styles.line}>
                  {[contact.note, contact.phone].filter(Boolean).join(', ')}
                </p>
              </div>
              <a
                href={`tel:${contact.phone.replace(/[^\d+]/g, '')}`}
                className={styles.call}
                aria-label={`Ligar para ${contact.name}`}
              >
                <Phone size={20} aria-hidden />
              </a>
            </li>
          ))}
        </PlanSection>
      )
    )
  })
}
