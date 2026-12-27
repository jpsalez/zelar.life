import { NavLink } from 'react-router'
import { useIsDesktop } from '../../hooks/useIsDesktop.ts'
import styles from './NavItem.module.css'
import type { Screen } from './navigation.ts'

type NavItemProps = {
  screen: Screen
  variant?: 'side' | 'hotbar'
  badge?: number // o que espera resposta
  onClick?: () => void
}

export default function NavItem({
  screen: { to, label, icon: Icon },
  variant = 'side',
  badge = 0,
  onClick,
}: NavItemProps) {
  // No computador o relatório abre dentro da própria tela, com endereço dele.
  const isDesktop = useIsDesktop()
  return (
    <NavLink
      to={to}
      end={!isDesktop}
      className={styles[variant]}
      onClick={onClick}
    >
      <Icon size={24} strokeWidth={1.6} aria-hidden className={styles.icon} />
      <span className={styles.label}>{label}</span>
      {badge > 0 && (
        <span className={styles.badge} aria-label={`${badge} para responder`}>
          {badge}
        </span>
      )}
    </NavLink>
  )
}
