import { Check, ChevronsUpDown } from 'lucide-react'
import { useRef } from 'react'
import { type Patient, ROLE_LABELS } from '../../api/care.ts'
import styles from './AppLayout.module.css'

type PatientSwitcherProps = {
  patients: Patient[]
  current: Patient
  onSelect: (id: string) => void
}

// Inicial do nome sem o tratamento: "Dona Maria" vira "M".
const initial = (name: string) => name.split(' ').at(-1)?.[0]

// O papel é de quem usa, não do paciente: "Você é familiar responsável".
const yourRole = (patient: Patient) =>
  `Você é ${ROLE_LABELS[patient.role].toLowerCase()}`

export default function PatientSwitcher({
  patients,
  current,
  onSelect,
}: PatientSwitcherProps) {
  const list = useRef<HTMLDivElement>(null)

  return (
    <>
      <button
        type="button"
        popoverTarget="patients"
        className={styles.switcher}
        aria-label={`Paciente: ${current.name}. Trocar de paciente`}
      >
        <span className={styles.avatar}>{initial(current.name)}</span>
        <span className={styles.patientText}>
          <strong>{current.name}</strong>
          <span>{yourRole(current)}</span>
        </span>
        <ChevronsUpDown size={16} aria-hidden className={styles.chevron} />
      </button>

      <div id="patients" popover="auto" ref={list} className={styles.menu}>
        <p className={styles.menuTitle}>Trocar de paciente</p>
        {patients.map((patient) => (
          <button
            key={patient.id}
            type="button"
            className={styles.option}
            aria-current={patient.id === current.id}
            onClick={() => {
              onSelect(patient.id)
              list.current?.hidePopover()
            }}
          >
            <span className={styles.avatar}>{initial(patient.name)}</span>
            <span className={styles.patientText}>
              <strong>{patient.name}</strong>
              <span>{yourRole(patient)}</span>
            </span>
            {patient.id === current.id && (
              <Check size={18} aria-hidden className={styles.selected} />
            )}
          </button>
        ))}
      </div>
    </>
  )
}
