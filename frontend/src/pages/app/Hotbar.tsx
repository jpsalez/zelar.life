import { Ellipsis, X } from 'lucide-react'
import type { Ref } from 'react'
import { useLocation } from 'react-router'
import styles from './Hotbar.module.css'
import NavItem from './NavItem.tsx'
import { HOTBAR_SCREENS, SCREENS } from './navigation.ts'

type HotbarProps = {
  menuOpen: boolean
  pendingCount: number
  menuButton: Ref<HTMLButtonElement>
  onToggleMenu: () => void
  onNavigate: () => void
}

// Celular e tablet: a barra fixa de baixo. "Mais" desloca a tela e mostra o
// menu que fica atrás dela.
export default function Hotbar({
  menuOpen,
  pendingCount,
  menuButton,
  onToggleMenu,
  onNavigate,
}: HotbarProps) {
  const { pathname } = useLocation()
  // Nas telas que só estão no menu, é o "Mais" que fica marcado.
  const inMenu = !HOTBAR_SCREENS.some(({ to }) => to === pathname)

  return (
    <nav className={styles.hotbar} aria-label="Barra principal">
      {HOTBAR_SCREENS.map((screen) => (
        <NavItem
          key={screen.to}
          screen={screen}
          variant="hotbar"
          badge={screen === SCREENS.inbox ? pendingCount : 0}
          onClick={onNavigate}
        />
      ))}
      <button
        ref={menuButton}
        type="button"
        className={styles.menu}
        aria-expanded={menuOpen}
        aria-label={menuOpen ? 'Fechar menu' : 'Mais telas'}
        data-active={inMenu || menuOpen}
        onClick={onToggleMenu}
      >
        <span>
          <Ellipsis size={24} aria-hidden />
          <X size={24} aria-hidden />
        </span>
        Mais
      </button>
    </nav>
  )
}
