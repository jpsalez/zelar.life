import { Check } from 'lucide-react'
import { useId, useState } from 'react'
import { firstName } from '../../../api/auth.ts'
import type { Caregiver, Gap, Shift } from '../../../api/schedule.ts'
import { formatLongDay, toISODate } from '../../../utils/date.ts'
import styles from './CardContent.module.css'
import { daySegments, rangeLabel } from './dates.ts'
import FormField from './FormField.tsx'
import { endsNextDay, rangeOf, valuesFromRange } from './formValues.ts'

type WhoCoversProps = {
  slot: Gap // o horário a agendar
  caregivers: Caregiver[]
  shifts: Shift[] // os da tela, para dizer quem já fica no dia
  userId: string
  onSlot: (slot: Gap) => void
  onChoose: (caregiver: Caregiver) => void
  onAdjust: (caregiverId: string) => void
  busy: boolean
}

// O miolo do cartão "Quem fica?": o horário, que dá para acertar ali, e a pessoa.
export default function WhoCovers({
  slot,
  caregivers,
  shifts,
  userId,
  onSlot,
  onChoose,
  onAdjust,
  busy,
}: WhoCoversProps) {
  const [chosenId, setChosenId] = useState('')
  const name = useId()
  const day = toISODate(new Date(slot.start))
  const shiftOf = (caregiver: Caregiver) =>
    shifts.find(
      (shift) =>
        shift.caregiver.id === caregiver.id &&
        // Também o que veio da noite anterior.
        daySegments(day, [shift], []).length > 0,
    )
  // Sem escolha ainda, vem marcado quem não tem turno no dia.
  const chosen =
    caregivers.find(({ id }) => id === chosenId) ??
    caregivers.find((caregiver) => !shiftOf(caregiver)) ??
    caregivers[0]

  const times = valuesFromRange(new Date(slot.start), new Date(slot.end), '')

  function changeTime(patch: { start: string } | { end: string }) {
    // Campo apagado: fica o horário que estava.
    if (Object.values(patch).includes('')) return
    const { start, end } = rangeOf({ ...times, ...patch })
    onSlot({ start: start.toISOString(), end: end.toISOString() })
  }

  return (
    <>
      <p className={styles.subtitle}>{formatLongDay(day)}</p>
      <div className={styles.times}>
        <FormField label="Começa">
          <input
            type="time"
            value={times.start}
            onChange={(event) => changeTime({ start: event.target.value })}
          />
        </FormField>
        <FormField label="Termina">
          <input
            type="time"
            value={times.end}
            onChange={(event) => changeTime({ end: event.target.value })}
          />
        </FormField>
      </div>
      {endsNextDay(times) && times.end !== '00:00' && (
        <p className={styles.subtitle}>Termina no dia seguinte</p>
      )}
      {!chosen && (
        <p className={styles.subtitle}>
          Ninguém da equipe faz plantões ainda. Veja Família e cuidadores.
        </p>
      )}
      <ul className={styles.people}>
        {caregivers.map((caregiver) => {
          const shift = shiftOf(caregiver)
          return (
            <li key={caregiver.id}>
              <label className={styles.person}>
                <span className={styles.name}>
                  {caregiver.name}
                  <span className={styles.support}>
                    {shift
                      ? `Já fica neste dia, ${rangeLabel(shift)}`
                      : 'Sem turno neste dia'}
                  </span>
                </span>
                <input
                  type="radio"
                  name={name}
                  className={styles.radio}
                  checked={caregiver.id === chosen?.id}
                  onChange={() => setChosenId(caregiver.id)}
                />
                <span className={styles.mark} aria-hidden>
                  <Check size={16} strokeWidth={3} />
                </span>
              </label>
            </li>
          )
        })}
      </ul>
      {chosen && (
        <>
          {chosen.id !== userId && (
            <p className={styles.note}>
              {firstName(chosen)} recebe um aviso para confirmar.
            </p>
          )}
          <button
            type="button"
            className={`button ${styles.primary}`}
            disabled={busy}
            onClick={() => onChoose(chosen)}
          >
            Agendar {firstName(chosen)}
          </button>
        </>
      )}
      <button
        type="button"
        className={`button button-secondary ${styles.adjust}`}
        onClick={() => onAdjust(chosen?.id ?? '')}
      >
        Repetir e mais opções
      </button>
    </>
  )
}
