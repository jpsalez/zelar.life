import { Menu, X } from 'lucide-react'
import type { Ref } from 'react'
import { useLocation } from 'react-router'
import EmergencyButton from './emergency/EmergencyButton.tsx'
import styles from './Hotbar.module.css'
import NavItem from './NavItem.tsx'
import { HOTBAR_SCREENS, SCREENS } from './navigation.ts'

type HotbarProps = {
  menuOpen: boolean
  pendingCount: number // a Caixa de entrada fica no menu
  menuButton: Ref<HTMLButtonElement>
  onToggleMenu: () => void
  onNavigate: () => void
  onEmergency: () => void
}

// Celular e tablet: a barra fixa de baixo, com o menu no meio.
export default function Hotbar({
  menuOpen,
  pendingCount,
  menuButton,
  onToggleMenu,
  onNavigate,
  onEmergency,
}: HotbarProps) {
  const { pathname } = useLocation()
  // Nas telas que só estão no menu, é o botão do meio que fica marcado.
  const inMenu = !HOTBAR_SCREENS.some(({ to }) => to === pathname)
  const item = (screen: (typeof HOTBAR_SCREENS)[number]) => (
    <NavItem screen={screen} variant="hotbar" onClick={onNavigate} />
  )

  return (
    <nav className={styles.hotbar} aria-label="Barra principal">
      {item(SCREENS.tasks)}
      {item(SCREENS.assistant)}
      <button
        ref={menuButton}
        type="button"
        className={styles.menu}
        aria-expanded={menuOpen}
        aria-label={`${menuOpen ? 'Fechar menu' : 'Abrir menu'}${pendingCount ? `, ${pendingCount} para responder` : ''}`}
        data-active={inMenu || menuOpen}
        onClick={onToggleMenu}
      >
        <span>
          <Menu size={26} aria-hidden />
          <X size={26} aria-hidden />
          {pendingCount > 0 && !menuOpen && <small>{pendingCount}</small>}
        </span>
        Menu
      </button>
      {item(SCREENS.schedule)}
      <EmergencyButton className={styles.emergency} onClick={onEmergency} />
    </nav>
  )
}
