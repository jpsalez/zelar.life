import {
  Baby,
  BedDouble,
  ChevronRight,
  Ellipsis,
  GlassWater,
  Droplets,
  Footprints,
  HeartPulse,
  type LucideIcon,
  Pill,
  RotateCw,
  Sparkles,
  TriangleAlert,
  Utensils,
} from 'lucide-react'
import { FORM_TYPES, type FormType, TYPE_LABELS } from './recordLabels.ts'
import styles from './RecordTypeList.module.css'

const ICONS: Record<FormType, LucideIcon> = {
  medication: Pill,
  meal: Utensils,
  bath: Droplets,
  vitals: HeartPulse,
  exercise: Footprints,
  sleep: BedDouble,
  incident: TriangleAlert,
  hygiene: Sparkles,
  hydration: GlassWater,
  repositioning: RotateCw,
  diaper: Baby,
  walk: Footprints,
  other: Ellipsis,
}

type RecordTypeListProps = {
  onSelect: (type: FormType) => void
}

export default function RecordTypeList({ onSelect }: RecordTypeListProps) {
  return (
    <ul className={styles.list}>
      {FORM_TYPES.map((type) => {
        const Icon = ICONS[type]
        return (
          <li key={type}>
            <button
              type="button"
              className={styles.row}
              onClick={() => onSelect(type)}
            >
              <Icon size={20} aria-hidden className={styles.icon} />
              {TYPE_LABELS[type]}
              <ChevronRight size={20} aria-hidden className={styles.icon} />
            </button>
          </li>
        )
      })}
    </ul>
  )
}
