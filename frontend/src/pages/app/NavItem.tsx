import { NavLink } from 'react-router'
import styles from './AppLayout.module.css'
import type { Screen } from './navigation.ts'

type NavItemProps = {
  screen: Screen
  className: string
  badge?: number
  onClick?: () => void
}

export default function NavItem({
  screen: { to, label, icon: Icon },
  className,
  badge = 0,
  onClick,
}: NavItemProps) {
  return (
    <NavLink to={to} end className={className} onClick={onClick}>
      <span className={styles.iconSlot}>
        <Icon size={20} aria-hidden />
        {badge > 0 && (
          <span className={styles.badge} aria-label={`${badge} não lidas`}>
            {badge}
          </span>
        )}
      </span>
      {label}
    </NavLink>
  )
}
