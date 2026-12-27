import { Plus, X } from 'lucide-react'
import { useRef } from 'react'
import styles from './TimesField.module.css'

type TimesFieldProps = {
  times: string[]
  onChange: (times: string[]) => void
}

// Os horários do dia: cada um um campo de hora com "x" para tirar.
export default function TimesField({ times, onChange }: TimesFieldProps) {
  const container = useRef<HTMLDivElement>(null)
  const addButton = useRef<HTMLButtonElement>(null)

  // Tirar um horário leva o foco ao seguinte, ou ao botão de adicionar.
  function remove(index: number) {
    onChange(times.filter((_, at) => at !== index))
    requestAnimationFrame(() => {
      const inputs = container.current?.querySelectorAll('input')
      ;(inputs?.[index] ?? addButton.current)?.focus()
    })
  }

  return (
    <div className={styles.field}>
      <span className="label">Horários</span>
      <div ref={container} className={styles.times}>
        {times.map((time, index) => (
          <span key={index} className={styles.time}>
            <input
              type="time"
              required
              aria-label={`Horário ${index + 1}`}
              value={time}
              onChange={(event) =>
                onChange(
                  times.map((other, at) =>
                    at === index ? event.target.value : other,
                  ),
                )
              }
            />
            <button
              type="button"
              aria-label={
                time
                  ? `Remover o horário das ${time}`
                  : `Remover o horário ${index + 1}`
              }
              className={styles.remove}
              onClick={() => remove(index)}
            >
              <X size={16} aria-hidden />
            </button>
          </span>
        ))}
        <button
          ref={addButton}
          type="button"
          className={styles.add}
          aria-label="Adicionar horário"
          onClick={() => onChange([...times, '12:00'])}
        >
          <Plus size={20} aria-hidden />
          Horário
        </button>
      </div>
    </div>
  )
}
