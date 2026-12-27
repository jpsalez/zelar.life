import styles from './Assistant.module.css'

// A região fica sempre na tela, para o leitor anunciar quando começa.
export default function Thinking({ active }: { active: boolean }) {
  return (
    <p className={styles.thinking} role="status">
      {active && (
        <>
          <span className={styles.dots} aria-hidden>
            <i />
            <i />
            <i />
          </span>
          Pensando…
        </>
      )}
    </p>
  )
}
