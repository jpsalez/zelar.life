import FormError from '../../components/FormError.tsx'
import Sheet from '../../components/Sheet.tsx'
import styles from './plan/DialogForm.module.css'

type EndShiftConfirmProps = {
  open: boolean
  patientName: string
  startedAt: string
  pending: boolean
  error: string
  onConfirm: () => void
  onCancel: () => void
}

// A confirmação única de encerrar o turno, de qualquer ponto do app.
export default function EndShiftConfirm({
  open,
  patientName,
  startedAt,
  pending,
  error,
  onConfirm,
  onCancel,
}: EndShiftConfirmProps) {
  return (
    <Sheet open={open} size="dialog" title="Encerrar turno?" onClose={onCancel}>
      <div className={styles.dialog}>
        <p className={styles.text}>
          Você está em turno com {patientName} desde {startedAt}.
        </p>
        <FormError message={error} />
        <div className={styles.actions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={onCancel}
          >
            Continuar em turno
          </button>
          <button
            type="button"
            className="button"
            disabled={pending}
            onClick={onConfirm}
          >
            Encerrar turno
          </button>
        </div>
      </div>
    </Sheet>
  )
}
