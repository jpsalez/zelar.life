import {
  Check,
  HeartPulse,
  type LucideIcon,
  Mic,
  Pill,
  Utensils,
} from 'lucide-react'
import styles from './HowSection.module.css'
import landing from './Landing.module.css'

// O espaço que não quebra mantém a pressão inteira na linha.
const SAID =
  '“Dei a losartana às oito, ela tomou o café todo e a pressão deu 13\u00a0por\u00a08.”'

const RECORDS: { icon: LucideIcon; title: string; detail: string }[] = [
  { icon: Pill, title: 'Losartana 50 mg', detail: 'Às 8h' },
  { icon: Utensils, title: 'Café', detail: 'Comeu tudo' },
  { icon: HeartPulse, title: 'Pressão', detail: '13 por 8' },
]

const TASKS = [
  { title: 'Losartana 50 mg', time: '08:00', done: true },
  { title: 'Medir pressão', time: '08:30', done: true },
  { title: 'Almoço', time: '12:00', done: false },
]

// Uma frase do começo ao fim: dita, separada e vista pela família.
export default function HowSection() {
  return (
    <section id="como-funciona" className={landing.section}>
      <div className={landing.wrap}>
        <h2 className={landing.title} data-reveal>
          Você conta, o Zelar organiza
        </h2>
        <ol className={styles.steps}>
          <li data-reveal>
            <h3 className={landing.subtitle}>Fale do seu jeito</h3>
            <p>Por voz ou por texto, como já faz no WhatsApp.</p>
            <p className={`${styles.piece} ${styles.said}`}>
              <Mic size={22} aria-hidden />
              {SAID}
            </p>
          </li>
          <li data-reveal>
            <h3 className={landing.subtitle}>Vira registro</h3>
            <p>Cada coisa no seu lugar, e dá para editar ou desfazer.</p>
            <ul className={styles.piece}>
              {RECORDS.map(({ icon: Icon, title, detail }) => (
                <li key={title}>
                  <Icon size={20} aria-hidden />
                  <strong>{title}</strong>
                  <span>{detail}</span>
                </li>
              ))}
            </ul>
          </li>
          <li data-reveal>
            <h3 className={landing.subtitle}>A família acompanha</h3>
            <p>O que foi feito e o que falta, de qualquer lugar.</p>
            <ul className={styles.piece}>
              {TASKS.map(({ title, time, done }) => (
                <li key={title}>
                  <i className={styles.mark} data-done={done || undefined}>
                    {done && <Check size={14} strokeWidth={3} aria-hidden />}
                  </i>
                  <strong>{title}</strong>
                  <span>{done ? 'Feito' : time}</span>
                </li>
              ))}
            </ul>
          </li>
        </ol>
      </div>
    </section>
  )
}
