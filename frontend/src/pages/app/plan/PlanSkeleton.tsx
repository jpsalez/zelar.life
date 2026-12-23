import styles from './PlanSkeleton.module.css'

const ROWS = [1, 2, 3, 4]

// Carregando: a frase e linhas cinzas com a altura da lista, para a tela não
// pular quando os dados chegam.
export default function PlanSkeleton() {
  return (
    <div className={styles.skeleton} role="status">
      <p className={styles.text}>Carregando o plano...</p>
      <ul className={styles.list} aria-hidden>
        {ROWS.map((row) => (
          <li key={row} className={styles.row}>
            <span className={styles.title} />
            <span className={styles.line} />
          </li>
        ))}
      </ul>
    </div>
  )
}
