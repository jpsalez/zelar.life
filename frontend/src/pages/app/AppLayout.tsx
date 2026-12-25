import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { Navigate, Outlet, useLocation, useNavigate } from 'react-router'
import { firstName, getCurrentUser, subscribeSession } from '../../api/auth.ts'
import {
  canReport,
  getPatientList,
  loadPatients,
  subscribePatients,
} from '../../api/care.ts'
import InlineNotice from '../../components/InlineNotice.tsx'
import StatusMessage from '../../components/StatusMessage.tsx'
import { useIsDesktop } from '../../hooks/useIsDesktop.ts'
import { useSyncChange } from '../../offline/useOffline.ts'
import { setTimeZone, toISODate } from '../../utils/date.ts'
import AccountMenu from './AccountMenu.tsx'
import styles from './AppLayout.module.css'
import EmergencyBanner from './emergency/EmergencyBanner.tsx'
import EmergencyButton from './emergency/EmergencyButton.tsx'
import EmergencyConfirm from './emergency/EmergencyConfirm.tsx'
import EmergencyScreen from './emergency/EmergencyScreen.tsx'
import { useEmergency } from './emergency/useEmergency.ts'
import Hotbar from './Hotbar.tsx'
import NoPatient from './NoPatient.tsx'
import PatientSwitcher from './PatientSwitcher.tsx'
import { NAV_BY_ROLE, SCREENS } from './navigation.ts'
import ReadHandoffBanner from './ReadHandoffBanner.tsx'
import ShiftControl from './ShiftControl.tsx'
import SideNav from './SideNav.tsx'
import SignOutConfirm from './sync/SignOutConfirm.tsx'
import SyncStrip from './sync/SyncStrip.tsx'
import { useOfflineData } from './sync/useOfflineData.ts'
import { useSignOut } from './sync/useSignOut.ts'
import type { AppContext, NewPatientContext } from './useAppContext.ts'
import { useMenuDrag } from './useMenuDrag.ts'
import { usePendingCount } from './usePendingCount.ts'
import { useShifts } from './useShifts.ts'
import { useTodayTasks } from './useTodayTasks.ts'

export default function AppLayout() {
  const user = useSyncExternalStore(subscribeSession, getCurrentUser)
  // Outra conta é outra árvore: nada do que estava na tela passa adiante.
  return <AppShell key={user?.id} />
}

// A casca do aplicativo: menu, barra do topo (celular e telas sem painel), a
// tela e a barra de baixo (celular e tablet). As telas do dia trazem o próprio painel de contexto (ver DayLayout).
function AppShell() {
  const navigate = useNavigate()
  const location = useLocation()
  const user = useSyncExternalStore(subscribeSession, getCurrentUser)
  const list = useSyncExternalStore(subscribePatients, getPatientList)
  const patients = list.patients ?? []
  const [chosenId, setPatientId] = useState('')
  const patient = patients.find(({ id }) => id === chosenId) ?? patients[0]
  const patientId = patient?.id ?? ''
  // Antes de qualquer tela formatar uma data.
  setTimeZone(patient?.timeZone)
  const [openedAt] = useState(() => new Date())
  const today = toISODate(openedAt)
  const [menuWanted, setMenuOpen] = useState(false)
  const isDesktop = useIsDesktop()
  const menuOpen = menuWanted && !isDesktop
  const menuButton = useRef<HTMLButtonElement>(null)
  const drag = useMenuDrag(menuOpen, (open) =>
    open ? setMenuOpen(true) : closeMenu(),
  )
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
    startError,
    refreshShift,
  } = useShifts(patientId, openHandoff)
  const emergency = useEmergency(patientId)
  const leaving = useSignOut(() => navigate('/entrar'))
  useSyncChange(refreshSummary)
  useOfflineData(patients)

  function closeMenus() {
    document.querySelector<HTMLElement>(':popover-open')?.hidePopover()
    setMenuOpen(false)
  }

  // Onde o turno começa e termina.
  function openHandoff(id: string) {
    closeMenus()
    setPatientId(id)
    navigate('/passagem-de-turno')
  }

  function closeMenu() {
    setMenuOpen(false)
    menuButton.current?.focus()
  }

  const signedIn = user !== null
  const { pendingCount, refreshPendingCount } = usePendingCount(
    signedIn,
    location.pathname,
  )
  useEffect(() => {
    if (signedIn) void loadPatients()
  }, [signedIn])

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

  if (!list.patients) {
    return list.error ? (
      <StatusMessage
        kind="error"
        message={list.error}
        onRetry={() => void loadPatients()}
      />
    ) : (
      <StatusMessage kind="loading" message="Carregando…" />
    )
  }

  if (!patient) {
    const newPatient: NewPatientContext = {
      user,
      patients,
      selectPatient: setPatientId,
    }
    return (
      <>
        <NoPatient onSignOut={leaving.request}>
          {location.pathname === '/pacientes/novo' && (
            <Outlet context={newPatient} />
          )}
        </NoPatient>
        <SignOutConfirm {...leaving.confirm} />
      </>
    )
  }

  const shiftElsewhere =
    patients.find(({ id }) => id === elsewherePatientId)?.name ?? null
  // A passagem não é do familiar que nunca cuidou; o relatório não é de quem
  // só cuida.
  const screens = NAV_BY_ROLE[patient.role].filter(
    (screen) =>
      (screen !== SCREENS.handoff ||
        patient.role !== 'family' ||
        patient.hadShift ||
        shift !== null) &&
      (screen !== SCREENS.report || canReport(patient)),
  )

  function requestEndShift() {
    if (activeShift) openHandoff(activeShift.patientId)
  }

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
    refreshShift,
    refreshSummary: () => {
      refreshSummary()
      refreshPendingCount()
    },
    pendingCount,
    callEmergency: emergency.open,
    checkEmergency: emergency.refresh,
    // Se nem guardar deu, resta pedir de novo, com o 192 à mão.
    raiseEmergency: (draft, messageId) =>
      void emergency.raise(draft, messageId).catch(emergency.open),
  }

  return (
    <div className={styles.app} {...drag.handlers}>
      <SideNav
        screens={screens}
        pendingCount={pendingCount}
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
          onNavigate={closeMenus}
          onSignOut={leaving.request}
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

          <SyncStrip />
          {shift && <ReadHandoffBanner patientId={patient.id} />}

          <main className={styles.main}>
            <InlineNotice message={startError} />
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
        pendingCount={pendingCount}
        menuButton={menuButton}
        onToggleMenu={() => (menuOpen ? closeMenu() : setMenuOpen(true))}
        onNavigate={() => setMenuOpen(false)}
        onEmergency={() => {
          setMenuOpen(false)
          emergency.open()
        }}
      />

      <EmergencyConfirm
        open={emergency.confirming}
        pending={emergency.trigger.pending}
        failed={emergency.trigger.error !== ''}
        onConfirm={() => emergency.trigger.run(firstName(user))}
        onCancel={emergency.cancel}
      />
      <EmergencyScreen patientName={patient.name} state={emergency} />
      <SignOutConfirm {...leaving.confirm} />
    </div>
  )
}
