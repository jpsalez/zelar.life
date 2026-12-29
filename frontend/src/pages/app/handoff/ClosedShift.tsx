import { Check } from 'lucide-react'
import { useEffect, useId, useRef, useState } from 'react'
import { firstName } from '../../../api/auth.ts'
import type { Handoff } from '../../../api/handoff.ts'
import Sheet from '../../../components/Sheet.tsx'
import { formatClock } from '../../../utils/date.ts'
import EmergencyButton from '../emergency/EmergencyButton.tsx'
import { useAppContext } from '../useAppContext.ts'
import styles from './ClosedShift.module.css'
import HandoffContent from './HandoffContent.tsx'
import SentObservations from './SentObservations.tsx'

type ClosedShiftProps = {
  handoff: Handoff | null // falta nos turnos abertos antes de ela existir
  queuedAt?: string // encerrado só neste aparelho, por enquanto
  onDone: () => void
}

const clock = (iso: string) => formatClock(new Date(iso))

// Tela própria do turno encerrado, só com o que o servidor devolveu.
export default function ClosedShift({
  handoff,
  queuedAt,
  onDone,
}: ClosedShiftProps) {
  const { user, callEmergency } = useAppContext()
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [reading, setReading] = useState(false)

  useEffect(() => dialog.current?.showModal(), [])

  const endedAt = queuedAt ?? handoff?.shiftEnd
  const receiver = handoff?.to ?? 'quem organiza o cuidado'
  const rows = handoff && [
    ['Turno', `${clock(handoff.shiftStart)} às ${clock(handoff.shiftEnd)}`],
    [
      'Ficou',
      handoff.pending
        .map(({ title, decision }) =>
          decision?.decision === 'wontDo'
            ? `${title}, não será feito`
            : `${title}, para ${receiver}`,
        )
        .join('\n') || 'Nada pendente',
    ],
    ['Passagem', `Enviada para ${receiver}`],
  ]

  return (
    <dialog
      ref={dialog}
      className={styles.screen}
      aria-labelledby={titleId}
      onClose={onDone}
    >
      <EmergencyButton onClick={callEmergency} className={styles.emergency} />
      <div className={styles.head}>
        <Check size={48} aria-hidden />
        <h2 id={titleId}>Bom descanso, {firstName(user)}.</h2>
        <p>
          {endedAt ? `Turno encerrado às ${clock(endedAt)}` : 'Turno encerrado'}
        </p>
        {queuedAt && <p>A passagem será enviada quando houver internet.</p>}
      </div>
      <div className={styles.body}>
        {rows && (
          <dl className={`card ${styles.receipt}`}>
            {rows.map(([term, value]) => (
              <div key={term}>
                <dt>{term}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
        )}
        {handoff &&
        (handoff.note || handoff.audios?.length || handoff.notes?.length) ? (
          <section className="card">
            <h3 className={styles.observationsTitle}>Observações enviadas</h3>
            {handoff.note && <p className={styles.written}>{handoff.note}</p>}
            <SentObservations handoff={handoff} />
          </section>
        ) : null}
        <div className={styles.actions}>
          <button type="button" className="button" onClick={onDone}>
            Concluir
          </button>
          {handoff && (
            <button
              type="button"
              className="button button-secondary"
              onClick={() => setReading(true)}
            >
              Ver a passagem
            </button>
          )}
        </div>
      </div>
      {handoff && (
        <Sheet
          open={reading}
          title="Passagem"
          onClose={() => setReading(false)}
        >
          {reading && <HandoffContent handoff={handoff} />}
        </Sheet>
      )}
    </dialog>
  )
}
