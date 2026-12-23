import { Siren } from 'lucide-react'
import styles from './EmergencyButton.module.css'

type EmergencyButtonProps = { onClick: () => void; className?: string }

export default function EmergencyButton({
  onClick,
  className = '',
}: EmergencyButtonProps) {
  return (
    <button
      type="button"
      className={`${styles.button} ${className}`}
      onClick={onClick}
    >
      <Siren size={20} aria-hidden />
      Emergência
    </button>
  )
}
