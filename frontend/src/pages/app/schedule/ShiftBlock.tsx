import { Plus } from 'lucide-react'
import type { Gap, Shift, ShiftStatus } from '../../../api/schedule.ts'
import { compactRange, isPast, type Segment, segmentRange } from './dates.ts'
import styles from './ShiftBlock.module.css'
import { STATUS_LABELS } from './status.ts'

type ShiftBlockProps = {
  segment: Segment
  layout: 'grid' | 'list'
  onShift: (shift: Shift, anchor: HTMLElement) => void
  // Falta quando ninguém pode cobrir o horário (familiar, ou horário que já passou).
  onGap?: (gap: Gap, anchor: HTMLElement) => void
  gapAction: string // "Cobrir" ou "Me prontifico"
  busy: boolean // uma gravação em andamento
}

const SHOWN_STATUSES: ShiftStatus[] = [
  'awaiting_confirmation',
  'not_started',
  'in_progress',
  'awaiting_approval',
]

// O bloco de um turno ou de um horário vago, na grade e na lista do dia.
export default function ShiftBlock({
  segment,
  layout,
  onShift,
  onGap,
  gapAction,
  busy,
}: ShiftBlockProps) {
  const range =
    layout === 'grid'
      ? compactRange(segment.from, segment.to)
      : segmentRange(segment)

  if (segment.kind === 'gap') {
    const { gap } = segment
    const coverable = onGap && !isPast(gap.end)
    const content = (
      <>
        <span className={styles.name}>Sem ninguém</span>
        <span className={styles.range}>{range}</span>
        {coverable && (
          <span className={styles.cover}>
            <Plus size={16} aria-hidden />
            {gapAction}
          </span>
        )}
      </>
    )
    if (!coverable) {
      return (
        <div data-layout={layout} className={`${styles.block} ${styles.gap}`}>
          {content}
        </div>
      )
    }
    return (
      <button
        type="button"
        data-layout={layout}
        className={`${styles.block} ${styles.gap}`}
        aria-label={`Sem ninguém, ${range}. ${gapAction}`}
        disabled={busy}
        onClick={(event) => onGap(gap, event.currentTarget)}
      >
        {content}
      </button>
    )
  }

  const { shift } = segment
  const status = SHOWN_STATUSES.includes(shift.status)
    ? STATUS_LABELS[shift.status]
    : null
  return (
    <button
      type="button"
      data-layout={layout}
      className={`${styles.block} ${styles[shift.status]}`}
      aria-label={`${shift.caregiver.name}, ${range}${status ? `, ${status}` : ''}`}
      onClick={(event) => onShift(shift, event.currentTarget)}
    >
      <span className={styles.name}>{shift.caregiver.name}</span>
      <span className={styles.range}>{range}</span>
      {status && <span className={styles.status}>{status}</span>}
    </button>
  )
}
