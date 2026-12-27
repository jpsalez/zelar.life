import type { InboxItem } from '../../../api/inbox.ts'
import Sheet from '../../../components/Sheet.tsx'
import dialogStyles from '../plan/DialogForm.module.css'

type DeclineDialogProps = {
  item: InboxItem | null
  onClose: () => void
  onConfirm: (item: InboxItem) => void
}

// Desistir de um plantão pede uma confirmação curta.
export default function DeclineDialog({
  item,
  onClose,
  onConfirm,
}: DeclineDialogProps) {
  // Só nestes o "Não posso" pode encerrar a série.
  const mayEndSeries =
    item?.kind === 'shift_assigned' || item?.kind === 'shift_changed'

  return (
    <Sheet
      open={item !== null}
      size="dialog"
      title="Avisar que não pode?"
      onClose={onClose}
    >
      {item && (
        <div className={dialogStyles.dialog}>
          <p className={dialogStyles.text}>
            {item.detail}. O horário fica sem ninguém
            {mayEndSeries && ' e, se o turno se repete, a série é encerrada'}.
          </p>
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
              onClick={() => onConfirm(item)}
            >
              Não posso
            </button>
          </div>
        </div>
      )}
    </Sheet>
  )
}
