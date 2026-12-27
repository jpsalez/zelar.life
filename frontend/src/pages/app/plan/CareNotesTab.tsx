import type { CareNote } from '../../../api/plan.ts'
import PlanRow from './PlanRow.tsx'
import PlanSection from './PlanSection.tsx'
import styles from './PlanText.module.css'

const GROUPS: { kind: CareNote['kind']; title: string }[] = [
  { kind: 'restriction', title: 'Restrições' },
  { kind: 'protocol', title: 'O que fazer se...' },
]

type CareNotesTabProps = {
  notes: CareNote[]
  onOpen?: (note: CareNote) => void // só para quem pode editar
}

export default function CareNotesTab({ notes, onOpen }: CareNotesTabProps) {
  return GROUPS.map(({ kind, title }) => {
    const items = notes.filter((note) => note.kind === kind)
    return (
      items.length > 0 && (
        <PlanSection key={kind} title={title}>
          {items.map((note) =>
            onOpen ? (
              <PlanRow
                key={note.id}
                title={note.title}
                lines={[note.text]}
                onOpen={() => onOpen(note)}
              />
            ) : (
              <li key={note.id} className={styles.item}>
                <div>
                  <p className={styles.title}>{note.title}</p>
                  <p className={styles.line}>{note.text}</p>
                </div>
              </li>
            ),
          )}
        </PlanSection>
      )
    )
  })
}
