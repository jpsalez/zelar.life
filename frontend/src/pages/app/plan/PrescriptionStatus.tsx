import PrescriptionButton from './PrescriptionButton.tsx'
import styles from './DialogForm.module.css'

type PrescriptionStatusProps =
  | { state: 'reading'; onCancel: () => void }
  | {
      state: 'unreadable'
      message?: string
      onFile: (photo: File) => void
      onManual: () => void
    }

// Os dois avisos da foto da receita: lendo (com "Cancelar") e não consegui ler.
export default function PrescriptionStatus(props: PrescriptionStatusProps) {
  if (props.state === 'reading') {
    return (
      <div className={styles.dialog}>
        <p className={styles.text}>
          Isso leva alguns segundos. Você vai conferir tudo antes de salvar.
        </p>
        <div
          className={styles.progress}
          role="progressbar"
          aria-label="Lendo"
        />
        <div className={styles.actions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={props.onCancel}
          >
            Cancelar
          </button>
        </div>
      </div>
    )
  }

  return (
    <div className={styles.dialog}>
      <p className={styles.text}>
        {props.message ??
          'Não consegui ler a receita. Tente outra foto, com mais luz e sem dobras, ou preencha à mão.'}
      </p>
      <div className={styles.actions}>
        <button
          type="button"
          className="button button-secondary"
          onClick={props.onManual}
        >
          Preencher à mão
        </button>
        <PrescriptionButton
          className="button"
          label="Tentar outra foto"
          onFile={props.onFile}
        />
      </div>
    </div>
  )
}
