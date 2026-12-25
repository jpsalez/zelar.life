import { useState } from 'react'
import FormError from '../../components/FormError.tsx'
import Sheet from '../../components/Sheet.tsx'
import patientStyles from '../app/patient/Patient.module.css'
import dialogStyles from '../app/plan/DialogForm.module.css'

type DeclineInviteProps = {
  open: boolean
  pending: boolean
  error: string
  onDecline: (note: string) => void
  onClose: () => void
}

const MAX_LENGTH = 500

export default function DeclineInvite({
  open,
  pending,
  error,
  onDecline,
  onClose,
}: DeclineInviteProps) {
  const [note, setNote] = useState('')

  return (
    <Sheet
      open={open}
      size="dialog"
      title="Quer avisar por quê?"
      onClose={onClose}
    >
      <div className={dialogStyles.dialog}>
        <textarea
          className={patientStyles.textArea}
          aria-label="Motivo (opcional)"
          placeholder="Opcional"
          rows={3}
          maxLength={MAX_LENGTH}
          value={note}
          onChange={(event) => setNote(event.target.value)}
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
            disabled={pending}
            onClick={() => onDecline(note.trim())}
          >
            Recusar
          </button>
        </div>
      </div>
    </Sheet>
  )
}
