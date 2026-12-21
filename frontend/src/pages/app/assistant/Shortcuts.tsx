import { Link } from 'react-router'
import type { Shortcut } from '../navigation.ts'
import styles from './Assistant.module.css'

export default function Shortcuts({ items }: { items: Shortcut[] }) {
  return (
    <nav className={styles.shortcuts} aria-label="Atalhos">
      {items.map(({ to, label, icon: Icon, count, detail }) => (
        <Link key={to} to={to} className={styles.shortcut}>
          <span className={styles.shortcutIcon}>
            <Icon size={18} aria-hidden />
          </span>
          <strong>{label}</strong>
          {count && <span className={styles.count}>{count}</span>}
          <span className={styles.detail}>{detail}</span>
        </Link>
      ))}
    </nav>
  )
}
