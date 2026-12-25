import { useId, useState } from 'react'
import type { Caregiver, Shift, ShiftInput } from '../../../api/schedule.ts'
import FormError from '../../../components/FormError.tsx'
import InlineNotice from '../../../components/InlineNotice.tsx'
import { useAction } from '../../../hooks/useAction.ts'
import { type Option, radioKeyHandler } from '../../../utils/radio.ts'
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
  onCancel: () => void
  notice?: string
}

const REPEAT_OPTIONS: Option<RepeatKind>[] = [
  { value: 'none', label: 'Não repete' },
  { value: 'daily', label: 'Todo dia' },
  { value: 'weekdays', label: 'Dias da semana' },
  { value: 'rotation', label: 'Revezamento' },
  { value: 'every_n_days', label: 'A cada N dias' },
]

// Segunda a domingo; o número é o `Date.getDay()`.
const WEEKDAY_BUTTONS = [
  { day: 1, initial: 'S', name: 'segunda' },
  { day: 2, initial: 'T', name: 'terça' },
  { day: 3, initial: 'Q', name: 'quarta' },
  { day: 4, initial: 'Q', name: 'quinta' },
  { day: 5, initial: 'S', name: 'sexta' },
  { day: 6, initial: 'S', name: 'sábado' },
  { day: 0, initial: 'D', name: 'domingo' },
]

export default function ShiftForm({
  initial,
  caregivers,
  shifts,
  editingId,
  hideRepeat,
  onSubmit,
  onCancel,
  notice = '',
}: ShiftFormProps) {
  const [values, setValues] = useState(initial)
  const repeatLabelId = useId()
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
  const repeatValues = repeatOptions.map((option) => option.value)

  return (
    <form
      className={styles.form}
      onSubmit={(event) => {
        event.preventDefault()
        run()
      }}
    >
      <InlineNotice message={notice} />
      <FormField label="Pessoa">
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
      <FormField label="Data">
        <input
          type="date"
          required
          value={values.date}
          onChange={(event) => change({ date: event.target.value })}
        />
      </FormField>
      <div className={styles.pair}>
        <FormField label="Início">
          <input
            type="time"
            required
            value={values.start}
            onChange={(event) => change({ start: event.target.value })}
          />
        </FormField>
        <FormField label="Fim">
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
          <div className={styles.group}>
            <span id={repeatLabelId}>Repetição</span>
            <div
              role="radiogroup"
              aria-labelledby={repeatLabelId}
              className={styles.chips}
              onKeyDown={radioKeyHandler(
                repeatValues,
                values.repeat,
                (repeat) => change({ repeat }),
              )}
            >
              {repeatOptions.map((option) => (
                <button
                  key={option.value}
                  type="button"
                  role="radio"
                  aria-checked={option.value === values.repeat}
                  tabIndex={option.value === values.repeat ? 0 : -1}
                  className={styles.chip}
                  onClick={() => change({ repeat: option.value })}
                >
                  {option.label}
                </button>
              ))}
            </div>
          </div>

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
          Ninguém da equipe faz plantões ainda. Em Família e cuidadores, marque
          "Cuidar em plantões" ou convide um cuidador.
        </p>
      )}
      <FormError message={error} />
      <div className={styles.actions}>
        <button
          type="submit"
          className="button"
          disabled={pending || !caregiverId || !isComplete(values)}
        >
          Salvar turno
        </button>
        <button
          type="button"
          className={`button ${styles.cancel}`}
          onClick={onCancel}
        >
          Cancelar
        </button>
      </div>
    </form>
  )
}
