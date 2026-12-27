import { ChevronLeft } from 'lucide-react'
import { useLocation } from 'react-router'
import type { Patient } from '../../api/care.ts'
import EmergencyButton from './emergency/EmergencyButton.tsx'
import { HOTBAR_SCREENS, SCREENS } from './navigation.ts'
import PatientSwitcher from './PatientSwitcher.tsx'
import ShiftControl from './ShiftControl.tsx'
import styles from './TopBar.module.css'

type TopBarProps = {
  patients: Patient[]
  patient: Patient
  onSelectPatient: (id: string) => void
  inShift: boolean
  shiftElsewhere: string | null
  onToggleShift: () => void
  onEmergency: () => void
  onBack: () => void // celular: de volta ao menu de onde a tela saiu
}

// Igual em toda tela: o paciente e a emergência. No computador, também o
// turno, que no celular fica no menu.
export default function TopBar({
  patients,
  patient,
  onSelectPatient,
  inShift,
  shiftElsewhere,
  onToggleShift,
  onEmergency,
  onBack,
}: TopBarProps) {
  const { pathname } = useLocation()
  const menuScreen = Object.values(SCREENS).find(
    (screen) => screen.to === pathname && !HOTBAR_SCREENS.includes(screen),
  )

  return (
    <header className={`${styles.bar} ${menuScreen ? styles.inner : ''}`}>
      {menuScreen && (
        <button type="button" className={styles.back} onClick={onBack}>
          <ChevronLeft size={20} aria-hidden />
          {menuScreen.label}
        </button>
      )}
      <PatientSwitcher
        patients={patients}
        current={patient}
        onSelect={onSelectPatient}
        className={styles.patient}
      />
      <div className={styles.desktop}>
        <ShiftControl
          started={inShift}
          elsewhere={shiftElsewhere}
          onClick={onToggleShift}
        />
      </div>
      <EmergencyButton onClick={onEmergency} />
    </header>
  )
}
