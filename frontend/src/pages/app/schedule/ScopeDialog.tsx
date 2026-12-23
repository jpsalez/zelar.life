import type { Scope, Shift } from '../../../api/schedule.ts'
import Sheet from '../../../components/Sheet.tsx'
import { periodLabel } from './dates.ts'
import styles from './ScopeDialog.module.css'

type ScopeDialogProps = {
  action: 'edit' | 'cancel'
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
  const verb = action === 'edit' ? 'Mudar' : 'Cancelar'

  return (
    <Sheet open={open} size="dialog" title={`${verb} turno`} onClose={onClose}>
      {shift && (
        <div className={styles.body}>
          <p className={styles.text}>
            {shift.seriesId
              ? `Este turno se repete (${shift.caregiver.name}, ${periodLabel(shift)}). ${verb} só este ou também os próximos?`
              : `${verb} o turno de ${shift.caregiver.name}, ${periodLabel(shift)}?`}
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
                  {verb} turno
                </button>
              </>
            )}
          </div>
        </div>
      )}
    </Sheet>
  )
}
