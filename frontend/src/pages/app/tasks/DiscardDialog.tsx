import Sheet from '../../../components/Sheet.tsx'
import dialogStyles from '../plan/DialogForm.module.css'

type DiscardDialogProps = {
  open: boolean
  onStay: () => void
  onDiscard: () => void
}

// Computador: a lista continua ao alcance com um registro pela metade.
export default function DiscardDialog({
  open,
  onStay,
  onDiscard,
}: DiscardDialogProps) {
  return (
    <Sheet
      open={open}
      size="dialog"
      title="Descartar o que você escreveu?"
      onClose={onStay}
    >
      <div className={dialogStyles.dialog}>
        <p className={dialogStyles.text}>O registro ainda não foi salvo.</p>
        <div className={dialogStyles.actions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={onDiscard}
          >
            Descartar
          </button>
          <button type="button" className="button" onClick={onStay}>
            Continuar escrevendo
          </button>
        </div>
      </div>
    </Sheet>
  )
}
