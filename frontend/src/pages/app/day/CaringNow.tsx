import Avatar from '../../../components/Avatar.tsx'
import { initials } from '../../../utils/initials.ts'
import ShiftControl from '../ShiftControl.tsx'
import { useAppContext } from '../useAppContext.ts'
import styles from './CaringNow.module.css'

// Só no computador; no celular o turno fica em "Trocar paciente" e na conta.
export default function CaringNow() {
  const { user, shift, shiftElsewhere, startShift, requestEndShift } =
    useAppContext()

  return (
    <section className={styles.caring}>
      <h2 className="label">Cuidando agora</h2>
      {shift ? (
        <p className={styles.who}>
          <Avatar label={initials(user.name)} />
          <span>
            {user.name}
            <small>Em turno desde {shift.startedAt}</small>
          </span>
        </p>
      ) : (
        <p className={styles.nobody}>Ninguém em turno agora.</p>
      )}
      <ShiftControl
        started={shift !== null}
        elsewhere={shiftElsewhere}
        onClick={shift ? requestEndShift : startShift}
        className={styles.action}
      />
    </section>
  )
}
