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
import { useServerEvent } from '../../hooks/useServerEvent.ts'
import { useToday } from '../../hooks/useToday.ts'
import { useSyncChange } from '../../offline/useOffline.ts'
import { setTimeZone } from '../../utils/date.ts'
import AccountMenu from './AccountMenu.tsx'
import styles from './AppLayout.module.css'
import EmergencyBanner from './emergency/EmergencyBanner.tsx'
import EmergencyConfirm from './emergency/EmergencyConfirm.tsx'
import EmergencyScreen from './emergency/EmergencyScreen.tsx'
import { useEmergency } from './emergency/useEmergency.ts'
import Hotbar from './Hotbar.tsx'
import NoPatient from './NoPatient.tsx'
import { NAV_GROUPS, type Screen, SCREENS } from './navigation.ts'
import ReadHandoffBanner from './ReadHandoffBanner.tsx'
import SideNav from './SideNav.tsx'
import SignOutConfirm from './sync/SignOutConfirm.tsx'
import SyncStrip from './sync/SyncStrip.tsx'
import TopBar from './TopBar.tsx'
import { useOfflineData } from './sync/useOfflineData.ts'
import { useSignOut } from './sync/useSignOut.ts'
import type { AppContext, NewPatientContext } from './useAppContext.ts'
import { useMenuDrag } from './useMenuDrag.ts'
import { useNotificationTarget } from './useNotificationTarget.ts'
import { usePendingCount } from './usePendingCount.ts'
import { useChosenPatient } from './useChosenPatient.ts'
import { useShifts } from './useShifts.ts'

export default function AppLayout() {
  const user = useSyncExternalStore(subscribeSession, getCurrentUser)
  // Outra conta é outra árvore: nada do que estava na tela passa adiante.
  return <AppShell key={user?.id} />
}

// A casca do aplicativo: menu, barra do topo, a tela e a barra de baixo
// (celular e tablet).
function AppShell() {
  const navigate = useNavigate()
  const location = useLocation()
  const user = useSyncExternalStore(subscribeSession, getCurrentUser)
  const list = useSyncExternalStore(subscribePatients, getPatientList)
  const patients = list.patients ?? []
  const [chosenId, setPatientId] = useChosenPatient(user?.id)
  const patient = patients.find(({ id }) => id === chosenId) ?? patients[0]
  const patientId = patient?.id ?? ''
  // Antes de qualquer tela formatar uma data.
  setTimeZone(patient?.timeZone)
  const today = useToday(patient?.timeZone)
  const [menuWanted, setMenuOpen] = useState(false)
  const isDesktop = useIsDesktop()
  const menuOpen = menuWanted && !isDesktop
  const menuButton = useRef<HTMLButtonElement>(null)
  const drag = useMenuDrag(menuOpen, (open) =>
    open ? setMenuOpen(true) : closeMenu(),
  )
  const [revision, setRevision] = useState(0)
  const refreshSummary = () => setRevision((current) => current + 1)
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
  // Sobe a `revision`: toda tela aberta do paciente busca de novo.
  useServerEvent('care', refreshSummary, patientId)
  useNotificationTarget(setPatientId)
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
  // O relatório não é de quem só cuida.
  const hidden = new Set<Screen>()
  if (!canReport(patient)) hidden.add(SCREENS.report)
  const groups = NAV_GROUPS.map(({ label, screens }) => ({
    label,
    screens: screens.filter((screen) => !hidden.has(screen)),
  }))

  function requestEndShift() {
    if (activeShift) openHandoff(activeShift.patientId)
  }

  // O "openTalk" quem acrescenta é o TalkLayer.
  const context: Omit<AppContext, 'openTalk'> = {
    user,
    patients,
    patient,
    selectPatient: setPatientId,
    today,
    revision,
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
        groups={groups}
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
          <TopBar
            patients={patients}
            patient={patient}
            onSelectPatient={setPatientId}
            inShift={shift !== null}
            shiftElsewhere={shiftElsewhere}
            onToggleShift={shift ? requestEndShift : startShift}
            onEmergency={emergency.open}
            onBack={() => setMenuOpen(true)}
          />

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
