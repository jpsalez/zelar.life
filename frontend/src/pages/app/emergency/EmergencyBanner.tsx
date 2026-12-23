import { Phone } from 'lucide-react'
import {
  canCloseEmergency,
  canMarkMistake,
  isMyEmergency,
} from '../../../api/emergency.ts'
import { formatClock } from '../../../utils/date.ts'
import styles from './EmergencyBanner.module.css'
import type { EmergencyState } from './useEmergency.ts'

type EmergencyBannerProps = { patientName: string; state: EmergencyState }

// Faixa no alto depois de respondida; o texto reabre a tela cheia.
export default function EmergencyBanner({
  patientName,
  state: { emergency, expanded, endedMessage, respond, close, open },
}: EmergencyBannerProps) {
  if (!emergency) {
    return (
      endedMessage && (
        <p className={styles.ended} role="status">
          {endedMessage}
        </p>
      )
    )
  }
  if (expanded) return null

  const coming = emergency.responders.find(({ action }) => action === 'coming')

  return (
    <div className={styles.banner} role="alert">
      <button type="button" className={styles.text} onClick={open}>
        {patientName} está passando mal
        {coming && (
          <small>
            {coming.name} está indo · {formatClock(new Date(coming.at))}
          </small>
        )}
        <small>{respond.error || close.error}</small>
      </button>
      <div className={styles.actions}>
        <a href="tel:192" className={styles.action}>
          <Phone size={18} aria-hidden />
          Ligar 192
        </a>
        {!coming && !isMyEmergency(emergency) && (
          <button
            type="button"
            className={styles.action}
            disabled={respond.pending}
            onClick={() => respond.run('coming')}
          >
            Estou indo
          </button>
        )}
        {canCloseEmergency(emergency) && (
          <button
            type="button"
            className={styles.action}
            disabled={close.pending}
            onClick={() => close.run('resolved')}
          >
            Resolvida
          </button>
        )}
        {canMarkMistake(emergency) && (
          <button
            type="button"
            className={styles.action}
            disabled={close.pending}
            onClick={() => close.run('mistake')}
          >
            Foi engano
          </button>
        )}
      </div>
    </div>
  )
}
