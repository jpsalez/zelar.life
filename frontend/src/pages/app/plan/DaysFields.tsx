import { useState } from 'react'
import type { Days } from '../../../api/plan.ts'
import { todayISO } from '../../../utils/date.ts'
import { WEEKDAY_SHORT } from '../../../utils/planText.ts'
import Chips from './Chips.tsx'
import { daysOfKind } from './daysDraft.ts'
import Field from './Field.tsx'
import MultiChips from './MultiChips.tsx'

type DaysFieldsProps = {
  label: string
  days: Days | null // null: falta escolher
  onChange: (days: Days) => void
}

const KINDS = [
  { value: 'every_day', label: 'Todos os dias' },
  { value: 'weekdays', label: 'Dias da semana' },
  { value: 'every_n_days', label: 'A cada N dias' },
] as const

const WEEKDAY_OPTIONS = WEEKDAY_SHORT.map((label, day) => ({
  value: String(day),
  label,
}))

const ONCE = { value: 'once', label: 'Um dia só' } as const

// Todos os dias, alguns dias da semana ou a cada N dias; usado pelos dois
// formulários. A tarefa que nasceu para um dia só continua assim.
export default function DaysFields({ label, days, onChange }: DaysFieldsProps) {
  const [wasOnce] = useState(days?.kind === 'once')

  return (
    <>
      <Chips
        label={label}
        options={wasOnce ? [ONCE] : [...KINDS]}
        value={days?.kind ?? null}
        onChange={(kind) => onChange(daysOfKind(kind))}
      />
      {days?.kind === 'weekdays' && (
        <MultiChips
          label="Quais dias"
          options={WEEKDAY_OPTIONS}
          values={days.days.map(String)}
          onChange={(values) =>
            onChange({ kind: 'weekdays', days: values.map(Number) })
          }
        />
      )}
      {days?.kind === 'once' && (
        <Field label="Dia">
          <input
            type="date"
            required
            min={todayISO()}
            value={days.date}
            onChange={(event) =>
              onChange({ ...days, date: event.target.value })
            }
          />
        </Field>
      )}
      {days?.kind === 'every_n_days' && (
        <>
          <Field label="A cada quantos dias">
            <input
              type="number"
              inputMode="numeric"
              min={2}
              required
              value={days.every}
              onChange={(event) =>
                onChange({ ...days, every: Number(event.target.value) })
              }
            />
          </Field>
          <Field label="Começando em">
            <input
              type="date"
              required
              value={days.from}
              onChange={(event) =>
                onChange({ ...days, from: event.target.value })
              }
            />
          </Field>
        </>
      )}
    </>
  )
}
