import styles from './Handoff.module.css'

type UnsentTextProps = {
  message: string
  text: string // para a pessoa copiar
  onDismiss: () => void
}

export default function UnsentText({
  message,
  text,
  onDismiss,
}: UnsentTextProps) {
  return (
    <section className={`card ${styles.stack}`}>
      <p role="alert">{message}</p>
      <p className={styles.note}>{text}</p>
      <button
        type="button"
        className={`text-action ${styles.end}`}
        onClick={onDismiss}
      >
        Descartar
      </button>
    </section>
  )
}
