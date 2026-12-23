import { Check } from 'lucide-react'
import { useId } from 'react'
import styles from './Assistant.module.css'

type ChoiceButtonsProps = {
  question: string
  options: string[]
  chosen?: string
  onChoose: (option: string) => void
}

export default function ChoiceButtons({
  question,
  options,
  chosen,
  onChoose,
}: ChoiceButtonsProps) {
  const questionId = useId()

  return (
    <div className={styles.choices}>
      <p id={questionId}>
        <strong>{question}</strong>
      </p>
      <div role="group" aria-labelledby={questionId} className={styles.chips}>
        {options.map((option) => (
          <button
            key={option}
            type="button"
            className={styles.chip}
            disabled={chosen !== undefined}
            aria-pressed={option === chosen}
            onClick={() => onChoose(option)}
          >
            {option === chosen && <Check size={16} aria-hidden />}
            {option}
          </button>
        ))}
      </div>
    </div>
  )
}
