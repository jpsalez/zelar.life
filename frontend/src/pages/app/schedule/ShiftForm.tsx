import { useState } from 'react'
import type { Caregiver, Shift, ShiftInput } from '../../../api/schedule.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import type { Option } from '../../../utils/radio.ts'
import FormField from './FormField.tsx'
import {
  endsNextDay,
  type FormValues,
  rangeOf,
  type RepeatKind,
  isComplete,
  toInput,
} from './formValues.ts'
import styles from './ShiftForm.module.css'

type ShiftFormProps = {
  initial: FormValues
  caregivers: Caregiver[]
  shifts: Shift[] // os da tela, para avisar de quem já está no horário
  editingId?: string
  // "Só este turno" de uma série: a repetição não se aplica.
  hideRepeat: boolean
  onSubmit: (input: ShiftInput) => Promise<void>
  notice?: string
}

const REPEAT_OPTIONS: Option<RepeatKind>[] = [
  { value: 'none', label: 'Não repete' },
  { value: 'daily', label: 'Todo dia' },
  { value: 'weekdays', label: 'Dias da semana' },
  { value: 'rotation', label: 'Revezamento' },
  { value: 'every_n_days', label: 'A cada N dias' },
]

// Domingo a sábado; o número é o `Date.getDay()`.
const WEEKDAY_BUTTONS = [
  { day: 0, initial: 'D', name: 'domingo' },
  { day: 1, initial: 'S', name: 'segunda' },
  { day: 2, initial: 'T', name: 'terça' },
  { day: 3, initial: 'Q', name: 'quarta' },
  { day: 4, initial: 'Q', name: 'quinta' },
  { day: 5, initial: 'S', name: 'sexta' },
  { day: 6, initial: 'S', name: 'sábado' },
]

export default function ShiftForm({
  initial,
  caregivers,
  shifts,
  editingId,
  hideRepeat,
  onSubmit,
  notice = '',
}: ShiftFormProps) {
  const [values, setValues] = useState(initial)
  // A lista pode chegar depois de o formulário abrir.
  const caregiverId = values.caregiverId || caregivers[0]?.id || ''
  const { run, error, pending } = useAction(() =>
    onSubmit(toInput({ ...values, caregiverId })),
  )
  const change = (patch: Partial<FormValues>) =>
    setValues((current) => ({ ...current, ...patch }))

  const { start, end } = rangeOf(values)
  const sharing = shifts.find(
    (shift) =>
      shift.id !== editingId &&
      new Date(shift.start) < end &&
      new Date(shift.end) > start,
  )
  const { hoursOn, hoursOff } = values.rotation
  // O revezamento de um turno pode não ser 12x36.
  const repeatOptions = REPEAT_OPTIONS.map((option) =>
    option.value === 'rotation'
      ? { ...option, label: `Revezamento ${hoursOn}x${hoursOff}` }
      : option,
  )

  return (
    <form
      className={styles.form}
      onSubmit={(event) => {
        event.preventDefault()
        run()
      }}
    >
      <InlineNotice message={notice} />
      <FormField label="Quem">
        <select
          value={caregiverId}
          onChange={(event) => change({ caregiverId: event.target.value })}
        >
          {caregivers.map(({ id, name }) => (
            <option key={id} value={id}>
              {name}
            </option>
          ))}
        </select>
      </FormField>
      <FormField label="Dia">
        <input
          type="date"
          required
          value={values.date}
          onChange={(event) => change({ date: event.target.value })}
        />
      </FormField>
      <div className={styles.pair}>
        <FormField label="Começa">
          <input
            type="time"
            required
            value={values.start}
            onChange={(event) => change({ start: event.target.value })}
          />
        </FormField>
        <FormField label="Termina">
          <input
            type="time"
            required
            value={values.end}
            onChange={(event) => change({ end: event.target.value })}
          />
        </FormField>
        {endsNextDay(values) && (
          <p className={styles.hint}>Termina no dia seguinte</p>
        )}
      </div>

      {!hideRepeat && (
        <>
          <FormField label="Repetir">
            <select
              value={values.repeat}
              onChange={(event) =>
                change({ repeat: event.target.value as RepeatKind })
              }
            >
              {repeatOptions.map(({ value, label }) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </select>
          </FormField>

          {values.repeat === 'weekdays' && (
            <div
              className={styles.days}
              role="group"
              aria-label="Dias da semana"
            >
              {WEEKDAY_BUTTONS.map(({ day, initial: letter, name }) => (
                <button
                  key={day}
                  type="button"
                  className={styles.day}
                  aria-label={name}
                  aria-pressed={values.weekdays.includes(day)}
                  onClick={() =>
                    change({
                      weekdays: values.weekdays.includes(day)
                        ? values.weekdays.filter((item) => item !== day)
                        : [...values.weekdays, day],
                    })
                  }
                >
                  {letter}
                </button>
              ))}
            </div>
          )}
          {!isComplete(values) && (
            <p className={styles.hint}>Escolha ao menos um dia da semana.</p>
          )}
          {values.repeat === 'rotation' && (
            <p className={styles.hint}>
              {hoursOn} horas de trabalho, {hoursOff} de folga
            </p>
          )}
          {values.repeat === 'every_n_days' && (
            <FormField label="A cada quantos dias">
              <input
                type="number"
                min={2}
                required
                value={values.every}
                onChange={(event) =>
                  change({ every: Number(event.target.value) })
                }
              />
            </FormField>
          )}
          {values.repeat !== 'none' && (
            <FormField label="Termina em">
              <select
                value={values.until ? 'date' : 'never'}
                onChange={(event) =>
                  change({
                    until: event.target.value === 'date' ? values.date : '',
                  })
                }
              >
                <option value="never">Nunca</option>
                <option value="date">Em uma data</option>
              </select>
            </FormField>
          )}
          {values.repeat !== 'none' && values.until && (
            <FormField label="Última data">
              <input
                type="date"
                required
                min={values.date}
                value={values.until}
                onChange={(event) => change({ until: event.target.value })}
              />
            </FormField>
          )}
        </>
      )}

      {sharing && (
        <p role="status" className={styles.notice}>
          A {sharing.caregiver.name} já está nesse horário. Dois cuidadores
          juntos é permitido.
        </p>
      )}
      {caregivers.length === 0 && (
        <p role="status" className={styles.notice}>
          Ninguém da equipe faz plantões ainda. Convide alguém em Família e
          cuidadores.
        </p>
      )}
      <FormError message={error} />
      <button
        type="submit"
        className="button"
        disabled={pending || !caregiverId || !isComplete(values)}
      >
        Salvar turno
      </button>
    </form>
  )
}
