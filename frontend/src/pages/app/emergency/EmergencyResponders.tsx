import type { Emergency } from '../../../api/emergency.ts'
import Avatar from '../../../components/Avatar.tsx'
import { formatClock } from '../../../utils/date.ts'
import { initials } from '../../../utils/initials.ts'
import styles from './EmergencyScreen.module.css'

const clock = (iso: string) => formatClock(new Date(iso))

// Quem respondeu e, para quem disparou, quem viu e quem ainda não viu.
export default function EmergencyResponders({
  responders,
  notified,
}: Pick<Emergency, 'responders' | 'notified'>) {
  const answered = responders.map(({ name, action, at }) => ({
    name,
    status: `${action === 'coming' ? 'Está indo, ' : 'Viu às '}${clock(at)}`,
  }))
  const others = (notified ?? [])
    .filter(({ name }) => !responders.some((one) => one.name === name))
    .map(({ name, seenAt }) => ({
      name,
      status: seenAt ? `Viu às ${clock(seenAt)}` : '',
    }))

  return (
    <section className={styles.responders}>
      <h3>{notified ? 'Quem foi avisado' : 'Quem respondeu'}</h3>
      <div className="card">
        <ul className={styles.rows}>
          {[...answered, ...others].map(({ name, status }) => (
            <li key={name}>
              <Avatar label={initials(name)} className={styles.avatar} />
              <p>
                <strong>{name}</strong>
                <span className={status ? styles.answer : undefined}>
                  {status || 'Ainda não viu'}
                </span>
              </p>
            </li>
          ))}
        </ul>
      </div>
    </section>
  )
}
