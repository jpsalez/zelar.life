import {
  Activity,
  ArrowLeftRight,
  Baby,
  Bath,
  Dumbbell,
  Droplet,
  Ellipsis,
  type LucideIcon,
  PersonStanding,
  Sparkles,
  Utensils,
} from 'lucide-react'
import type { RoutineType } from '../../../api/plan.ts'
import { ROUTINE_TYPE_LABELS } from '../../../utils/planText.ts'
import { radioKeyHandler } from '../../../utils/radio.ts'
import styles from './TypePicker.module.css'

const ICONS: Record<RoutineType, LucideIcon> = {
  meal: Utensils,
  bath: Bath,
  hygiene: Sparkles,
  vitals: Activity,
  exercise: Dumbbell,
  hydration: Droplet,
  repositioning: ArrowLeftRight,
  diaper: Baby,
  walk: PersonStanding,
  other: Ellipsis,
}

const TYPES = Object.keys(ICONS) as RoutineType[]

type TypePickerProps = {
  value: RoutineType
  onChange: (type: RoutineType) => void
}

// O tipo de cuidado em ícones grandes, um grupo de rádio.
export default function TypePicker({ value, onChange }: TypePickerProps) {
  return (
    <div
      role="radiogroup"
      aria-label="Que tipo de cuidado?"
      className={styles.grid}
      onKeyDown={radioKeyHandler(TYPES, value, onChange)}
    >
      {TYPES.map((type) => {
        const Icon = ICONS[type]
        return (
          <button
            key={type}
            type="button"
            role="radio"
            aria-checked={type === value}
            tabIndex={type === value ? 0 : -1}
            className={styles.type}
            onClick={() => onChange(type)}
          >
            <Icon size={24} aria-hidden />
            {ROUTINE_TYPE_LABELS[type]}
          </button>
        )
      })}
    </div>
  )
}
