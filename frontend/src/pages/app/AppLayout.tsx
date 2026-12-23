import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { Navigate, Outlet, useLocation, useNavigate } from 'react-router'
import { firstName, getCurrentUser, signOut } from '../../api/auth.ts'
import { getPatients, subscribePatients } from '../../api/care.ts'
import { useIsDesktop } from '../../hooks/useIsDesktop.ts'
import { todayISO } from '../../utils/date.ts'
import AccountMenu from './AccountMenu.tsx'
import styles from './AppLayout.module.css'
import EndShiftConfirm from './EndShiftConfirm.tsx'
import EmergencyBanner from './emergency/EmergencyBanner.tsx'
import EmergencyButton from './emergency/EmergencyButton.tsx'
import EmergencyConfirm from './emergency/EmergencyConfirm.tsx'
import EmergencyScreen from './emergency/EmergencyScreen.tsx'
import { useEmergency } from './emergency/useEmergency.ts'
import Hotbar from './Hotbar.tsx'
import NoPatient from './NoPatient.tsx'
import PatientSwitcher from './PatientSwitcher.tsx'
import { NAV_BY_ROLE } from './navigation.ts'
import ShiftControl from './ShiftControl.tsx'
import SideNav from './SideNav.tsx'
import type { AppContext, NewPatientContext } from './useAppContext.ts'
import { useMenuDrag } from './useMenuDrag.ts'
import { useShifts } from './useShifts.ts'
import { useTodayTasks } from './useTodayTasks.ts'

// A casca do aplicativo: menu, barra do topo (celular e telas sem painel), a
// tela e a barra de baixo (celular e tablet). As telas do dia trazem o próprio painel de contexto (ver DayLayout).
export default function AppLayout() {
  const navigate = useNavigate()
  const location = useLocation()
  const user = getCurrentUser()
  const patients = useSyncExternalStore(subscribePatients, getPatients)
  const [patientId, setPatientId] = useState(patients[0]?.id ?? '')
  const [menuWanted, setMenuOpen] = useState(false)
  const isDesktop = useIsDesktop()
  const menuOpen = menuWanted && !isDesktop
  const menuButton = useRef<HTMLButtonElement>(null)
  const drag = useMenuDrag(menuOpen, (open) =>
    open ? setMenuOpen(true) : closeMenu(),
  )
  const [today] = useState(todayISO)
  const { todayTasks, refresh: refreshSummary } = useTodayTasks(
    patientId,
    today,
  )
  const {
    activeShift,
    shift,
    elsewherePatientId,
    startShift,
    startShiftFor,
    confirmingEnd,
    requestEndShift,
    cancelEndShift,
    endShift,
  } = useShifts(patientId)
  const emergency = useEmergency(patientId)

  function closeMenu() {
    setMenuOpen(false)
    menuButton.current?.focus()
  }

  useEffect(() => {
    if (!menuOpen) return
    drag.body.current?.querySelector<HTMLElement>('a, button')?.focus()
    const closeOnEscape = (event: KeyboardEvent) => {
      // Com a conta aberta, o Esc é dela.
      if (event.key !== 'Escape' || document.querySelector(':popover-open'))
        return
      setMenuOpen(false)
      menuButton.current?.focus()
    }
    document.addEventListener('keydown', closeOnEscape)
    return () => document.removeEventListener('keydown', closeOnEscape)
  }, [menuOpen, drag.body])

  if (!user) return <Navigate to="/entrar" state={{ from: location }} replace />

  const patient = patients.find(({ id }) => id === patientId) ?? patients[0]

  function handleSignOut() {
    signOut()
    navigate('/entrar')
  }

  if (!patient) {
    const newPatient: NewPatientContext = {
      user,
      patients,
      selectPatient: setPatientId,
    }
    return (
      <NoPatient onSignOut={handleSignOut}>
        {location.pathname === '/pacientes/novo' && (
          <Outlet context={newPatient} />
        )}
      </NoPatient>
    )
  }

  const shiftElsewhere =
    patients.find(({ id }) => id === elsewherePatientId)?.name ?? null
  const shiftPatient = patients.find(({ id }) => id === activeShift?.patientId)

  const context: AppContext = {
    user,
    patients,
    patient,
    selectPatient: setPatientId,
    today,
    todayTasks,
    shift,
    activeShift,
    shiftElsewhere,
    startShift,
    startShiftFor,
    requestEndShift,
    endShift,
    refreshSummary,
    callEmergency: emergency.open,
  }

  return (
    <div className={styles.app} {...drag.handlers}>
      <SideNav
        screens={NAV_BY_ROLE[patient.role]}
        open={menuOpen}
        bodyRef={drag.body}
        onNavigate={closeMenu}
      >
        <AccountMenu
          user={user}
          shift={shift}
          shiftElsewhere={shiftElsewhere}
          onStartShift={startShift}
          onEndShift={requestEndShift}
          onSignOut={handleSignOut}
        />
      </SideNav>

      <div
        ref={drag.screen}
        className={`${styles.screen} ${menuOpen ? styles.open : ''}`}
        onTransitionEnd={({ target, currentTarget }) => {
          if (target === currentTarget) drag.settled()
        }}
      >
        <div className={styles.content} inert={menuOpen}>
          <EmergencyBanner patientName={patient.name} state={emergency} />
          <header className={styles.bar}>
            {/* Celular e tablet: só o nome; troca e turno ficam em "Trocar
                paciente". */}
            <p className={styles.name}>{patient.name}</p>
            <PatientSwitcher
              patients={patients}
              current={patient}
              onSelect={setPatientId}
              variant="bar"
              className={styles.patient}
            />
            {!shift && (
              <ShiftControl
                started={false}
                elsewhere={shiftElsewhere}
                onClick={startShift}
                className={styles.startShift}
              />
            )}
            <EmergencyButton
              className={styles.emergency}
              onClick={emergency.open}
            />
          </header>

          <main className={styles.main}>
            <Outlet key={patient.id} context={context} />
          </main>
        </div>
        {/* A tela deslocada fecha o menu; o teclado usa o botão da barra. */}
        <button
          type="button"
          className={styles.catcher}
          tabIndex={-1}
          aria-hidden
          onClick={closeMenu}
        />
      </div>

      <Hotbar
        menuOpen={menuOpen}
        menuButton={menuButton}
        onToggleMenu={() => (menuOpen ? closeMenu() : setMenuOpen(true))}
        onNavigate={() => setMenuOpen(false)}
        onEmergency={() => {
          setMenuOpen(false)
          emergency.open()
        }}
      />

      <EndShiftConfirm
        open={confirmingEnd}
        patientName={shiftPatient?.name ?? ''}
        startedAt={activeShift?.startedAt ?? ''}
        onConfirm={endShift}
        onCancel={cancelEndShift}
      />
      <EmergencyConfirm
        open={emergency.confirming}
        pending={emergency.trigger.pending}
        failed={emergency.trigger.error !== ''}
        onConfirm={() => emergency.trigger.run(firstName(user))}
        onCancel={emergency.cancel}
      />
      <EmergencyScreen patientName={patient.name} state={emergency} />
    </div>
  )
}
