import { Fragment } from 'react'
import styles from './AskSection.module.css'
import landing from './Landing.module.css'

const QUESTIONS = [
  {
    question: 'Quanta banana ela pode comer?',
    answer: 'O plano diz: no máximo meia por dia.',
    source: 'Plano de cuidados',
  },
  {
    question: 'Quem fica no domingo?',
    answer: 'Ninguém está marcado das 7h às 19h.',
    source: 'Escala',
  },
]

export default function AskSection() {
  return (
    <section className={landing.section}>
      <div className={`${landing.wrap} ${landing.split}`}>
        <div className={landing.text} data-reveal>
          <h2 className={landing.title}>Na dúvida, pergunte</h2>
          <p className={landing.lead}>
            O assistente conhece o plano de cuidados, os registros e a escala.
            Responde com o que está lá e mostra de onde tirou.
          </p>
          <p className={landing.lead}>
            Ele não receita nem muda remédio: quem decide é a família e o
            médico.
          </p>
        </div>
        <dl className={styles.talk} data-reveal>
          {QUESTIONS.map(({ question, answer, source }) => (
            <Fragment key={question}>
              <dt>{question}</dt>
              <dd>
                {answer}
                <span className="label">Fonte: {source}</span>
              </dd>
            </Fragment>
          ))}
        </dl>
      </div>
    </section>
  )
}
