import styles from './DaySection.module.css'
import landing from './Landing.module.css'

const MOMENTS = [
  {
    time: '07:00',
    title: 'O turno começa',
    text: 'Quem chega lê como foi a noite e o que ficou pendente.',
  },
  {
    time: '08:00',
    title: 'Hora do remédio',
    text: 'O aviso chega para quem está de turno. Se a dose atrasar, quem organiza o cuidado também sabe.',
  },
  {
    time: '15:00',
    title: 'A médica muda a dose',
    text: 'A família conta ao assistente e confirma. Quem cuida é avisado.',
  },
  {
    time: '19:00',
    title: 'Troca de turno',
    text: 'A passagem sai pronta, com o recado de quem está saindo.',
  },
]

export default function DaySection() {
  return (
    <section className={landing.section}>
      <div className={landing.wrap}>
        <h2 className={landing.title} data-reveal>
          Do primeiro remédio à troca de turno
        </h2>
        <div className={styles.sky} data-reveal aria-hidden>
          <svg viewBox="0 0 100 100" preserveAspectRatio="none">
            <path d="M0 100Q50-100 100 100" />
          </svg>
          <div className={styles.across}>
            <div className={styles.height}>
              <span className={styles.sun} />
            </div>
          </div>
        </div>
        <ol className={styles.moments}>
          {MOMENTS.map(({ time, title, text }) => (
            <li key={time} data-reveal>
              <time>{time}</time>
              <h3 className={landing.subtitle}>{title}</h3>
              <p>{text}</p>
            </li>
          ))}
        </ol>
      </div>
    </section>
  )
}
