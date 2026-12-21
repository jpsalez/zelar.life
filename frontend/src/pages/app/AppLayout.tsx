import { Ellipsis, LogOut } from 'lucide-react'
import { useRef, useState } from 'react'
import { Navigate, Outlet, useNavigate } from 'react-router'
import { getCurrentUser, signOut } from '../../api/auth.ts'
import { getPatients, getSummary, ROLE_LABELS } from '../../api/care.ts'
import Logo from '../../components/Logo.tsx'
import styles from './AppLayout.module.css'
import NavItem from './NavItem.tsx'
import PatientSwitcher from './PatientSwitcher.tsx'
import { NAV_BY_ROLE, SCREENS } from './navigation.ts'
import ShiftControl from './ShiftControl.tsx'

const MOBILE_TABS = 4

export default function AppLayout() {
  const navigate = useNavigate()
  const user = getCurrentUser()
  const patients = getPatients()
  const [patientId, setPatientId] = useState(patients[0].id)
  const more = useRef<HTMLDivElement>(null)

  if (!user) return <Navigate to="/entrar" replace />

  const patient = patients.find(({ id }) => id === patientId) ?? patients[0]
  const summary = getSummary(patient.id)
  const nav = NAV_BY_ROLE[patient.role]
  const badgeFor = (to: string) =>
    to === SCREENS.inbox.to ? summary.unread : 0

  function handleSignOut() {
    signOut()
    navigate('/entrar')
  }

  return (
    <div className={styles.app}>
      <aside className={styles.sidebar}>
        <Logo />
        <nav className={styles.sideNav} aria-label="Telas">
          {nav.map((screen) => (
            <NavItem
              key={screen.to}
              screen={screen}
              badge={badgeFor(screen.to)}
              className={styles.sideLink}
            />
          ))}
        </nav>
        <div className={styles.account}>
          <p>
            <strong>{user.name}</strong>
            <span>{ROLE_LABELS[patient.role]}</span>
          </p>
          <button
            type="button"
            className={styles.signOut}
            onClick={handleSignOut}
            aria-label="Sair"
          >
            <LogOut size={18} aria-hidden />
          </button>
        </div>
      </aside>

      <header className={styles.topbar}>
        <PatientSwitcher
          patients={patients}
          current={patient}
          onSelect={setPatientId}
        />
        <ShiftControl key={patient.id} />
      </header>

      <main className={styles.content}>
        <Outlet key={patient.id} context={{ user, patient, summary }} />
      </main>

      <nav className={styles.tabs} aria-label="Telas">
        {nav.slice(0, MOBILE_TABS).map((screen) => (
          <NavItem
            key={screen.to}
            screen={screen}
            badge={badgeFor(screen.to)}
            className={styles.tab}
          />
        ))}
        <button type="button" className={styles.tab} popoverTarget="more">
          <Ellipsis size={22} aria-hidden />
          Mais
        </button>
      </nav>

      <div id="more" popover="auto" ref={more} className={styles.more}>
        {nav.slice(MOBILE_TABS).map((screen) => (
          <NavItem
            key={screen.to}
            screen={screen}
            className={styles.moreLink}
            onClick={() => more.current?.hidePopover()}
          />
        ))}
        <button
          type="button"
          className={styles.moreLink}
          onClick={handleSignOut}
        >
          <LogOut size={20} aria-hidden />
          Sair
        </button>
      </div>
    </div>
  )
}
