import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import Sheet from '../../../components/Sheet.tsx'
import dialogStyles from '../plan/DialogForm.module.css'
import { useAppContext } from '../useAppContext.ts'

type EndShiftDialogProps = {
  open: boolean
  unsent: number // áudios que o servidor não aceitou
  error: string
  busy: boolean
  onConfirm: () => void
  onClose: () => void
}

export default function EndShiftDialog({
  open,
  unsent,
  error,
  busy,
  onConfirm,
  onClose,
}: EndShiftDialogProps) {
  const { patient, activeShift } = useAppContext()

  return (
    <Sheet
      open={open}
      size="dialog"
      title="Encerrar seu turno?"
      onClose={onClose}
    >
      <div className={dialogStyles.dialog}>
        <p className={dialogStyles.text}>
          Você está em turno com {patient.name} desde {activeShift?.startedAt}.
        </p>
        <InlineNotice
          message={
            unsent
              ? `${unsent === 1 ? 'Um áudio não foi enviado' : `${unsent} áudios não foram enviados`} e não vai na passagem. Volte para tentar de novo.`
              : ''
          }
        />
        <FormError message={error} />
        <div className={dialogStyles.actions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={onClose}
          >
            Voltar
          </button>
          <button
            type="button"
            className="button"
            disabled={busy}
            onClick={onConfirm}
          >
            {unsent ? 'Encerrar sem o áudio' : 'Encerrar turno'}
          </button>
        </div>
      </div>
    </Sheet>
  )
}
