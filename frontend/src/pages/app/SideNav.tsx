import type { CSSProperties, ReactNode, Ref } from 'react'
import Logo from '../../components/Logo.tsx'
import logoMark from '../../assets/logo-mark.webp'
import NavItem from './NavItem.tsx'
import { HOTBAR_SCREENS, type NavGroup, SCREENS } from './navigation.ts'
import styles from './SideNav.module.css'

type SideNavProps = {
  groups: NavGroup[]
  pendingCount: number
  open: boolean
  bodyRef: Ref<HTMLDivElement> // o conteúdo que o arraste move
  onNavigate: () => void
  children: ReactNode // a conta, no pé do menu
}

// A posição na sequência de entrada (ver `.item` no CSS).
const order = (position: number) => ({ '--order': position }) as CSSProperties

// Computador: menu azul à esquerda (só ícones na faixa intermediária).
// Celular e tablet: fica atrás da tela, que se desloca para mostrá-lo.
export default function SideNav({
  groups,
  pendingCount,
  open,
  bodyRef,
  onNavigate,
  children,
}: SideNavProps) {
  // Os que aparecem na gaveta do celular, na ordem em que entram.
  const drawer = groups
    .flatMap(({ screens }) => screens)
    .filter((screen) => !HOTBAR_SCREENS.includes(screen))

  return (
    <nav
      className={`${styles.nav} ${open ? styles.open : ''}`}
      aria-label="Telas"
    >
      <div className={styles.halo} data-menu-motion aria-hidden />
      <div ref={bodyRef} className={styles.body}>
        <div className={`${styles.brand} ${styles.item}`} data-menu-motion>
          <span className={styles.logo}>
            <Logo />
          </span>
          <img src={logoMark} alt="Zelar" className={styles.mark} />
        </div>
        <div
          className={`${styles.switch} ${styles.item}`}
          style={order(1)}
          data-menu-motion
        >
          <NavItem screen={SCREENS.switchPatient} onClick={onNavigate} />
        </div>
        {groups.map(({ label, screens }) => (
          <section key={label} className={styles.group} aria-label={label}>
            <p className={styles.groupLabel} aria-hidden>
              {label}
            </p>
            <ul className={styles.list}>
              {screens.map((screen) => {
                const inHotbar = HOTBAR_SCREENS.includes(screen)
                return (
                  <li
                    key={screen.to}
                    className={inHotbar ? styles.inHotbar : styles.item}
                    style={order(Math.min(2 + drawer.indexOf(screen), 5))}
                    data-menu-motion={inHotbar ? undefined : true}
                  >
                    <NavItem
                      screen={screen}
                      badge={screen === SCREENS.inbox ? pendingCount : 0}
                      onClick={onNavigate}
                    />
                  </li>
                )
              })}
            </ul>
          </section>
        ))}
        <div
          className={`${styles.footer} ${styles.item}`}
          style={order(5)}
          data-menu-motion
        >
          {children}
        </div>
      </div>
    </nav>
  )
}
