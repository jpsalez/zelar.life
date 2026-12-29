import { Link } from 'react-router'
import styles from './Hero.module.css'
import HousePhoto from './HousePhoto.tsx'
import landing from './Landing.module.css'
import VoiceToRecord from './VoiceToRecord.tsx'

export default function Hero() {
  return (
    <section className={styles.hero}>
      <div className={`${landing.wrap} ${styles.content}`}>
        <div className={styles.pitch}>
          <h1 className={styles.title} data-reveal>
            O cuidado de quem você ama, sempre bem informado
          </h1>
          <p className={landing.lead} data-reveal>
            Remédios, rotinas e turnos num lugar só, para a família e para quem
            cuida.
          </p>
          <div className={landing.actions} data-reveal>
            <Link to="/cadastro" className="button">
              Criar conta
            </Link>
            <a href="#como-funciona" className={landing.underlined}>
              Ver como funciona
            </a>
          </div>
        </div>
        <div className={styles.scene} data-reveal>
          <HousePhoto />
          <div className={styles.talk}>
            <VoiceToRecord />
          </div>
        </div>
      </div>
    </section>
  )
}
