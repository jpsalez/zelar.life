import type { CareNote } from '../../../api/plan.ts'
import PlanMessage from './PlanMessage.tsx'
import PlanSection from './PlanSection.tsx'
import styles from './PlanText.module.css'

const GROUPS: { kind: CareNote['kind']; title: string }[] = [
  { kind: 'restriction', title: 'Restrições' },
  { kind: 'protocol', title: 'O que fazer se...' },
]

export default function CareNotesTab({ notes }: { notes: CareNote[] }) {
  if (notes.length === 0) {
    return <PlanMessage title="Nenhuma restrição ou protocolo." />
  }

  return GROUPS.map(({ kind, title }) => {
    const items = notes.filter((note) => note.kind === kind)
    return (
      items.length > 0 && (
        <PlanSection key={kind} title={title} count={items.length}>
          {items.map((note) => (
            <li key={note.id} className={styles.item}>
              <div>
                <p className={styles.title}>{note.title}</p>
                <p className={styles.line}>{note.text}</p>
              </div>
            </li>
          ))}
        </PlanSection>
      )
    )
  })
}
