import { NavLink } from 'react-router'
import styles from './NavItem.module.css'
import type { Screen } from './navigation.ts'

type NavItemProps = {
  screen: Screen
  variant?: 'side' | 'hotbar'
  onClick?: () => void
}

export default function NavItem({
  screen: { to, label, icon: Icon },
  variant = 'side',
  onClick,
}: NavItemProps) {
  return (
    <NavLink to={to} end className={styles[variant]} onClick={onClick}>
      <Icon size={24} strokeWidth={1.6} aria-hidden className={styles.icon} />
      <span className={styles.label}>{label}</span>
    </NavLink>
  )
}
