import { useCallback, useState } from 'react'
import { closeShift } from '../../../api/handoff.ts'
import { hasCode } from '../../../api/http.ts'
import { getSchedule, type Shift } from '../../../api/schedule.ts'
import FormError from '../../../components/FormError.tsx'
import Sheet from '../../../components/Sheet.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { addDays } from '../../../utils/date.ts'
import { useLoad } from '../patient/useLoad.ts'
import dialogStyles from '../plan/DialogForm.module.css'
import { useAppContext } from '../useAppContext.ts'
import styles from './Handoff.module.css'

// Só o responsável: o turno de outra pessoa que passou do fim e segue aberto.
export default function OverdueShifts({ onClosed }: { onClosed: () => void }) {
  const { patient, user, today } = useAppContext()
  const load = useCallback(async () => {
    const { shifts } = await getSchedule(
      patient.id,
      addDays(today, -1),
      addDays(today, 1),
    )
    return shifts.filter(
      ({ status, end, caregiver, unscheduled }) =>
        status === 'in_progress' &&
        !unscheduled && // fora da escala não tem hora para acabar
        new Date(end) < new Date() &&
        caregiver.id !== user.id,
    )
  }, [patient.id, user.id, today])
  const { data, reload } = useLoad(load)
  const [closing, setClosing] = useState<Shift | null>(null)
  const close = useAction(async (shift: Shift) => {
    try {
      await closeShift(patient.id, shift.id)
    } catch (error) {
      if (!hasCode(error, 'shift_not_active')) throw error
    }
    setClosing(null)
    await reload()
    onClosed()
  })

  return (
    <>
      {data?.map((shift) => (
        <button
          key={shift.id}
          type="button"
          className={`button button-secondary ${styles.end}`}
          onClick={() => setClosing(shift)}
        >
          Encerrar turno de {shift.caregiver.name}
        </button>
      ))}
      <Sheet
        open={closing !== null}
        size="dialog"
        title="Encerrar turno?"
        onClose={() => {
          close.reset()
          setClosing(null)
        }}
      >
        {closing && (
          <div className={dialogStyles.dialog}>
            <p className={dialogStyles.text}>
              O turno de {closing.caregiver.name} passou do horário e continua
              aberto.
            </p>
            <FormError message={close.error} />
            <div className={dialogStyles.actions}>
              <button
                type="button"
                className="button button-secondary"
                onClick={() => setClosing(null)}
              >
                Voltar
              </button>
              <button
                type="button"
                className="button"
                disabled={close.pending}
                onClick={() => close.run(closing)}
              >
                Encerrar turno
              </button>
            </div>
          </div>
        )}
      </Sheet>
    </>
  )
}
