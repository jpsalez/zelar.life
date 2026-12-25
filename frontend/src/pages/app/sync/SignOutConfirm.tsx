import Sheet from '../../../components/Sheet.tsx'
import dialogStyles from '../plan/DialogForm.module.css'

type SignOutConfirmProps = {
  unsent: number // 0 fecha
  onStay: () => void
  onLeave: () => void
}

// Sair apaga o que está no aparelho: com envios pendentes, confirma (spec 15).
export default function SignOutConfirm({
  unsent,
  onStay,
  onLeave,
}: SignOutConfirmProps) {
  return (
    <Sheet
      open={unsent > 0}
      size="dialog"
      title="Sair da conta?"
      onClose={onStay}
    >
      <div className={dialogStyles.dialog}>
        <p className={dialogStyles.text}>
          {unsent === 1
            ? 'Há 1 registro não enviado. Sair apaga esse registro.'
            : `Há ${unsent} registros não enviados. Sair apaga esses registros.`}
        </p>
        <div className={dialogStyles.actions}>
          <button
            type="button"
            className="button button-secondary"
            onClick={onLeave}
          >
            Sair e apagar
          </button>
          <button type="button" className="button" onClick={onStay}>
            Ficar
          </button>
        </div>
      </div>
    </Sheet>
  )
}
