import type { Gap } from '../../../api/schedule.ts'
import { toISODate } from '../../../utils/date.ts'
import EmergencyButton from '../emergency/EmergencyButton.tsx'
import PatientSwitcher from '../PatientSwitcher.tsx'
import { useAppContext } from '../useAppContext.ts'
import { clock, dayLabel } from './dates.ts'
import styles from './GapsPanel.module.css'

type GapsPanelProps = {
  gaps: Gap[] | null // null enquanto carrega
  onGap?: (gap: Gap, anchor: HTMLElement) => void
  gapAction: string
  busy: boolean
}

// Computador: o paciente e, abaixo, os horários da semana sem ninguém.
export default function GapsPanel({
  gaps,
  onGap,
  gapAction,
  busy,
}: GapsPanelProps) {
  const { patients, patient, selectPatient, callEmergency } = useAppContext()

  return (
    <aside className={styles.panel} aria-label="Horários sem ninguém">
      <EmergencyButton className={styles.emergency} onClick={callEmergency} />
      <PatientSwitcher
        patients={patients}
        current={patient}
        onSelect={selectPatient}
        variant="heading"
      />
      <h2 className={`label ${styles.title}`}>Sem ninguém esta semana</h2>
      {gaps?.length === 0 && (
        <p className={styles.empty}>Todos os horários têm alguém.</p>
      )}
      <ul className={styles.list}>
        {gaps?.map((gap) => (
          <li key={gap.start} className={styles.row}>
            <p>
              <span className={styles.day}>
                {dayLabel(toISODate(new Date(gap.start)))}
              </span>
              <span className={styles.time}>
                {clock(gap.start)}-{clock(gap.end)}
              </span>
            </p>
            {onGap && (
              <button
                type="button"
                className={styles.cover}
                disabled={busy}
                onClick={(event) => onGap(gap, event.currentTarget)}
              >
                {gapAction}
              </button>
            )}
          </li>
        ))}
      </ul>
    </aside>
  )
}
