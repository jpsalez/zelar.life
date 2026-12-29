import styles from './EmergencySection.module.css'
import { HOUSE } from './house.ts'
import landing from './Landing.module.css'

export default function EmergencySection() {
  return (
    <section className={landing.section}>
      <div className={`${landing.wrap} ${landing.split}`}>
        <div className={styles.alarm} data-reveal aria-hidden>
          {[styles.ring, styles.ring, styles.house].map((className, index) => (
            <svg key={index} viewBox="0 0 935 953" className={className}>
              <path d={HOUSE} />
            </svg>
          ))}
          <span>192</span>
        </div>
        <div className={landing.text} data-reveal>
          <h2 className={landing.title}>Emergência não espera a IA</h2>
          <p className={landing.lead}>
            Queda, falta de ar, desmaio, dor no peito: uma regra fixa reconhece
            as palavras e avisa a família no app, com o 192 a um toque.
          </p>
          <p className={landing.lead}>
            Se ninguém atender em 2 minutos, quem organiza o cuidado recebe
            também um e-mail.
          </p>
        </div>
      </div>
    </section>
  )
}
