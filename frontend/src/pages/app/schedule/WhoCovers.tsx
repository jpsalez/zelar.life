import type { Caregiver } from '../../../api/schedule.ts'
import Avatar from '../../../components/Avatar.tsx'
import styles from './CardContent.module.css'

type WhoCoversProps = {
  caregivers: Caregiver[]
  onChoose: (caregiver: Caregiver) => void
  onAdjust: () => void
  busy: boolean
}

// O miolo do cartão "Quem cobre?" (o título é o horário do vago).
export default function WhoCovers({
  caregivers,
  onChoose,
  onAdjust,
  busy,
}: WhoCoversProps) {
  return (
    <>
      <p className={styles.subtitle}>Ninguém cobre este horário</p>
      <p className={`label ${styles.label}`}>Quem cobre?</p>
      {caregivers.length === 0 && (
        <p className={styles.subtitle}>
          Ninguém da equipe faz plantões ainda. Veja Família e cuidadores.
        </p>
      )}
      <ul className={styles.people}>
        {caregivers.map((caregiver) => (
          <li key={caregiver.id} className={styles.person}>
            <Avatar label={caregiver.name[0]} className={styles.avatar} />
            <span className={styles.name}>{caregiver.name}</span>
            <button
              type="button"
              className={styles.choose}
              aria-label={`Escolher ${caregiver.name}`}
              disabled={busy}
              onClick={() => onChoose(caregiver)}
            >
              Escolher
            </button>
          </li>
        ))}
      </ul>
      <button type="button" className={styles.link} onClick={onAdjust}>
        Ajustar horário, repetir ou outra pessoa
      </button>
    </>
  )
}
