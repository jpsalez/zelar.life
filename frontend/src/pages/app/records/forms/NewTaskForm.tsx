import { useState } from 'react'
import { type RoutineInput, type RoutineType } from '../../../../api/plan.ts'
import FormError from '../../../../components/FormError.tsx'
import TextField from '../../../../components/TextField.tsx'
import { useFormSubmit } from '../../../../hooks/useFormSubmit.ts'
import {
  addDays,
  atClock,
  clockNow,
  fromMinutes,
  toMinutes,
} from '../../../../utils/date.ts'
import {
  ROUTINE_TYPE_LABELS,
  VITAL_LABELS,
} from '../../../../utils/planText.ts'
import { toOptions } from '../../../../utils/radio.ts'
import MultiChips from '../../plan/MultiChips.tsx'
import { toDraft, toInput, validateRoutine } from '../../plan/routineDraft.ts'
import { useAppContext } from '../../useAppContext.ts'
import ChoiceGroup from '../../../../components/ChoiceGroup.tsx'
import styles from './RecordForm.module.css'

type NewTaskFormProps = {
  type: RoutineType
  onAdd: (input: RoutineInput) => Promise<void>
  onDone: () => void
}

const MEASURES = toOptions(VITAL_LABELS)
const LAST_MINUTE = 23 * 60 + 59
const DAYS = [
  { value: 'today', label: 'Hoje' },
  { value: 'tomorrow', label: 'Amanhã' },
  { value: 'other', label: 'Outra data' },
] as const

const nextHour = () =>
  fromMinutes(
    Math.min((Math.floor(toMinutes(clockNow()) / 60) + 1) * 60, LAST_MINUTE),
  )

// A tarefa de um dia só: dia, nome, hora e observação (nos sinais, o que medir).
export default function NewTaskForm({ type, onAdd, onDone }: NewTaskFormProps) {
  const { today } = useAppContext()
  const [draft, setDraft] = useState(() => ({
    ...toDraft(),
    type,
    name: type === 'other' ? '' : ROUTINE_TYPE_LABELS[type],
    time: nextHour(),
  }))
  const [day, setDay] = useState<(typeof DAYS)[number]['value']>('today')
  const [otherDate, setOtherDate] = useState('')
  const date = {
    today,
    tomorrow: addDays(today, 1),
    other: otherDate,
  }[day]
  const lastDate = addDays(today, 365)
  const change = (patch: Partial<typeof draft>) =>
    setDraft((current) => ({ ...current, ...patch }))

  const { handleSubmit, error, pending } = useFormSubmit(async () => {
    const task = {
      ...draft,
      recurrence: { kind: 'once' as const, date },
    }
    if (!task.name.trim()) throw new Error('Escreva o nome da tarefa.')
    const problem = validateRoutine(task)
    if (problem) throw new Error(problem)
    if (!date || date < today || date > lastDate) {
      throw new Error('Escolha um dia entre hoje e daqui a um ano.')
    }
    if (atClock(task.time, date) <= new Date()) {
      throw new Error('Essa hora já passou. Se já fez, use "Já foi feita".')
    }
    await onAdd(toInput(task))
    onDone()
  })

  return (
    <form className={styles.form} onSubmit={handleSubmit}>
      <div className={styles.fields}>
        <TextField
          required
          label="Nome"
          placeholder="Ex.: ligar para o médico"
          maxLength={100}
          value={draft.name}
          onChange={(event) => change({ name: event.target.value })}
        />
        {type === 'vitals' && (
          <MultiChips
            label="O que medir"
            options={MEASURES}
            values={draft.measure}
            onChange={(measure) => change({ measure })}
          />
        )}
        <ChoiceGroup
          compact
          label="Dia"
          options={[...DAYS]}
          value={day}
          onChange={setDay}
        />
        {day === 'other' && (
          <TextField
            required
            label="Data"
            type="date"
            min={today}
            max={lastDate}
            value={otherDate}
            onChange={(event) => setOtherDate(event.target.value)}
          />
        )}
        <TextField
          required
          label="Hora"
          type="time"
          value={draft.time}
          onChange={(event) => change({ time: event.target.value })}
        />
        <TextField
          label="Observação (opcional)"
          maxLength={500}
          value={draft.instructions}
          onChange={(event) => change({ instructions: event.target.value })}
        />
      </div>
      <div className={styles.footer}>
        <FormError message={error} />
        <button type="submit" className="button" disabled={pending}>
          Adicionar tarefa
        </button>
      </div>
    </form>
  )
}
