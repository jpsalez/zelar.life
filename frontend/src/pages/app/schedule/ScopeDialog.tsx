import type { Scope, Shift } from '../../../api/schedule.ts'
import Sheet from '../../../components/Sheet.tsx'
import { periodLabel } from './dates.ts'
import styles from './ScopeDialog.module.css'

export type ScopeAction = 'edit' | 'cancel' | 'decline' | 'confirm'

const WORDS: Record<ScopeAction, { verb: string; title: string }> = {
  edit: { verb: 'Mudar', title: 'Mudar turno' },
  cancel: { verb: 'Cancelar', title: 'Cancelar turno' },
  decline: { verb: 'Recusar', title: 'Avisar que não pode?' },
  confirm: { verb: 'Confirmar', title: 'Confirmar turno' },
}

type ScopeDialogProps = {
  action: ScopeAction
  shift: Shift | null
  open: boolean
  onChoose: (scope: Scope) => void
  onClose: () => void
}

// Turno de série pergunta "só este" ou "este e os próximos"; turno solto só
// confirma o cancelamento.
export default function ScopeDialog({
  action,
  shift,
  open,
  onChoose,
  onClose,
}: ScopeDialogProps) {
  const { verb, title } = WORDS[action]
  const single = action === 'decline' ? 'Não posso' : `${verb} turno`

  return (
    <Sheet open={open} size="dialog" title={title} onClose={onClose}>
      {shift && (
        <div className={styles.body}>
          <p className={styles.text}>
            {shift.seriesId
              ? `Este turno se repete (${shift.caregiver.name}, ${periodLabel(shift)}). ${verb} só este ou também os próximos?`
              : `${verb} o turno de ${shift.caregiver.name}, ${periodLabel(shift)}?`}
            {action === 'decline' && ' O horário fica sem ninguém.'}
          </p>
          <div className={styles.actions}>
            {shift.seriesId ? (
              <>
                <button
                  type="button"
                  className={`button ${styles.secondary}`}
                  onClick={() => onChoose('this')}
                >
                  Só este turno
                </button>
                <button
                  type="button"
                  className="button"
                  onClick={() => onChoose('following')}
                >
                  Este e os próximos
                </button>
              </>
            ) : (
              <>
                <button
                  type="button"
                  className={`button ${styles.secondary}`}
                  onClick={onClose}
                >
                  Voltar
                </button>
                <button
                  type="button"
                  className="button"
                  onClick={() => onChoose('this')}
                >
                  {single}
                </button>
              </>
            )}
          </div>
        </div>
      )}
    </Sheet>
  )
}
