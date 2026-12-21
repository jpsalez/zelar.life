import { Ellipsis, LogOut } from 'lucide-react'
import { useRef, useState } from 'react'
import { Navigate, Outlet, useLocation, useNavigate } from 'react-router'
import { getCurrentUser, signOut } from '../../api/auth.ts'
import { getPatients, ROLE_LABELS } from '../../api/care.ts'
import Logo from '../../components/Logo.tsx'
import styles from './AppLayout.module.css'
import NavItem from './NavItem.tsx'
import PatientSwitcher from './PatientSwitcher.tsx'
import { NAV_BY_ROLE, SCREENS } from './navigation.ts'
import ShiftControl from './ShiftControl.tsx'
import type { AppContext } from './useAppContext.ts'
import { useShifts } from './useShifts.ts'
import { useSummary } from './useSummary.ts'

const MOBILE_TABS = 4

export default function AppLayout() {
  const navigate = useNavigate()
  const location = useLocation()
  const user = getCurrentUser()
  const patients = getPatients()
  const [patientId, setPatientId] = useState(patients[0].id)
  const { summary, refresh: refreshSummary } = useSummary(patientId)
  const { shift, startShift, endShift } = useShifts(patientId)
  const more = useRef<HTMLDivElement>(null)

  if (!user) return <Navigate to="/entrar" state={{ from: location }} replace />

  const patient = patients.find(({ id }) => id === patientId) ?? patients[0]
  const nav = NAV_BY_ROLE[patient.role]
  const badgeFor = (to: string) =>
    to === SCREENS.inbox.to ? summary.unread : 0

  const context: AppContext = {
    user,
    patient,
    summary,
    shift,
    startShift,
    endShift,
    refreshSummary,
  }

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
        <ShiftControl shift={shift} onStart={startShift} onEnd={endShift} />
      </header>

      <main className={styles.content}>
        <Outlet key={patient.id} context={context} />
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
