import styles from './ScheduleSkeleton.module.css'

const BLOCKS = [1, 2, 3, 4]

// Carregando: a frase e blocos rosados, para a tela não pular quando chegam os dados.
export default function ScheduleSkeleton() {
  return (
    <div role="status">
      <p className={styles.text}>Carregando a escala...</p>
      <ul className={styles.blocks} aria-hidden>
        {BLOCKS.map((block) => (
          <li key={block} className={styles.block} />
        ))}
      </ul>
    </div>
  )
}
