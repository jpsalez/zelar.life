import { Check, ChevronsUpDown, UserPlus } from 'lucide-react'
import { useId, useRef } from 'react'
import { Link } from 'react-router'
import { canAddPatient, type Patient, ROLE_LABELS } from '../../api/care.ts'
import Avatar from '../../components/Avatar.tsx'
import { initial } from '../../utils/initials.ts'
import styles from './PatientSwitcher.module.css'

type PatientSwitcherProps = {
  patients: Patient[]
  current: Patient
  onSelect: (id: string) => void
  // "bar": na barra do topo. "heading": o nome grande do painel.
  variant: 'bar' | 'heading'
  className?: string
}

// O papel é de quem usa, não do paciente: "Você é familiar responsável".
const yourRole = (patient: Patient) =>
  `Você é ${ROLE_LABELS[patient.role].toLowerCase()}`

export default function PatientSwitcher({
  patients,
  current,
  onSelect,
  variant,
  className = '',
}: PatientSwitcherProps) {
  const list = useRef<HTMLDivElement>(null)
  const listId = useId()

  return (
    <>
      <button
        type="button"
        popoverTarget={listId}
        className={`${styles.switcher} ${styles[variant]} ${className}`}
        aria-label={`Paciente: ${current.name}. Trocar de paciente`}
      >
        <span className={styles.text}>
          <strong>{current.name}</strong>
          <span>{yourRole(current)}</span>
        </span>
        <ChevronsUpDown size={16} aria-hidden className={styles.chevron} />
      </button>

      <div
        id={listId}
        popover="auto"
        ref={list}
        className={`${styles.menu} ${styles[`${variant}Menu`]}`}
      >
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
            <Avatar label={initial(patient.name)} className={styles.avatar} />
            <span className={styles.text}>
              <strong>{patient.name}</strong>
              <span>{yourRole(patient)}</span>
            </span>
            {patient.id === current.id && (
              <Check size={18} aria-hidden className={styles.selected} />
            )}
          </button>
        ))}
        {canAddPatient(patients) && (
          <Link
            to="/pacientes/novo"
            className={`${styles.option} ${styles.add}`}
            onClick={() => list.current?.hidePopover()}
          >
            <UserPlus size={20} aria-hidden />
            Adicionar familiar
          </Link>
        )}
      </div>
    </>
  )
}
