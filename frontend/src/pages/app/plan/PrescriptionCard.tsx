import PrescriptionButton from './PrescriptionButton.tsx'
import styles from './PrescriptionCard.module.css'

// No computador, o cartão cinza no pé da lista de medicações. No celular a
// foto fica na barra de baixo (ver PlanActions).
export default function PrescriptionCard({
  onFile,
}: {
  onFile: (photo: File) => void
}) {
  return (
    <div className={styles.card}>
      <div>
        <p className={styles.title}>Tem uma receita nova?</p>
        <p className={styles.text}>
          Tire uma foto e confira os campos já preenchidos.
        </p>
      </div>
      <PrescriptionButton
        className={`button button-secondary ${styles.action}`}
        onFile={onFile}
      />
    </div>
  )
}
