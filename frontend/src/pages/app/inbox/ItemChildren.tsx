import type { InboxItem } from '../../../api/inbox.ts'
import { formatLongDay, toISODate } from '../../../utils/date.ts'
import styles from './Inbox.module.css'
import { doseDateOf } from './items.ts'

type ItemChildrenProps = { items: InboxItem[]; zone?: string }

// Os avisos juntados num só, um a um: do mais antigo para o mais novo, por dia.
export default function ItemChildren({ items, zone }: ItemChildrenProps) {
  const dayOf = (item: InboxItem) =>
    doseDateOf(item) ?? toISODate(new Date(item.happenedAt), zone)
  const ordered = items.toReversed()
  const days = [...new Set(ordered.map(dayOf))]

  return days.map((day) => (
    <section key={day}>
      <h3 className="label">{formatLongDay(day)}</h3>
      <ul className={styles.children}>
        {ordered
          .filter((item) => dayOf(item) === day)
          .map((child) => (
            <li key={child.id} className={styles.child}>
              {child.detail || child.title}
            </li>
          ))}
      </ul>
    </section>
  ))
}
