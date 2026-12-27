import { ChevronRight } from 'lucide-react'
import type { Gap, Shift, ShiftStatus } from '../../../api/schedule.ts'
import { isPast } from '../../../utils/date.ts'
import { hoursLabel, listRange, type Segment } from './dates.ts'
import styles from './ShiftBlock.module.css'

export type BlockActions = {
  onShift: (shift: Shift, anchor: HTMLElement) => void
  // Falta quando ninguém pode cobrir o horário (familiar, ou horário que já passou).
  onGap?: (gap: Gap, anchor: HTMLElement) => void
  gapAction: string // "Agendar" ou "Me prontifico"
  // Até quando dá para cobrir: quem se prontifica, só antes de começar.
  busy: boolean // uma gravação em andamento
  highlightId?: string // o turno que acabou de ser coberto
}

type ShiftBlockProps = BlockActions & {
  segment: Segment
  layout: 'grid' | 'list'
}

const NOTES: Partial<Record<ShiftStatus, string>> = {
  awaiting_confirmation: 'ainda não confirmou',
  not_started: 'não iniciado',
  in_progress: 'em turno',
  awaiting_approval: 'aguardando aprovação',
}

// O bloco de um turno ou de um horário vago, na grade e na lista do dia.
export default function ShiftBlock({
  segment,
  layout,
  onShift,
  onGap,
  gapAction,
  busy,
  highlightId,
}: ShiftBlockProps) {
  const range =
    layout === 'grid'
      ? hoursLabel(segment.from, segment.to)
      : listRange(segment)

  if (segment.kind === 'gap') {
    const { gap } = segment
    const coverable = onGap && !isPast(gap.end)
    const content = (
      <span className={styles.text}>
        <span className={styles.name}>Sem ninguém</span>
        <span className={styles.detail}>{range}</span>
        {coverable && <span className={styles.cover}>{gapAction}</span>}
      </span>
    )
    if (!coverable) {
      return (
        <div
          data-layout={layout}
          data-past={isPast(gap.end)}
          className={`${styles.block} ${styles.gap}`}
        >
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
  const note = NOTES[shift.status]
  const description = note ? `${range}, ${note}` : range
  // Na grade, o turno em andamento troca o horário por "Em turno".
  const current = layout === 'grid' && shift.status === 'in_progress'
  return (
    <button
      type="button"
      data-layout={layout}
      data-highlight={shift.id === highlightId}
      className={`${styles.block} ${styles[shift.status]}`}
      aria-label={`${shift.caregiver.name}, ${description}`}
      onClick={(event) => onShift(shift, event.currentTarget)}
    >
      <span className={styles.text}>
        <span className={styles.name}>{shift.caregiver.name}</span>
        {layout === 'list' ? (
          <>
            <span className={styles.detail}>{description}</span>
            <ChevronRight size={20} className={styles.chevron} aria-hidden />
          </>
        ) : (
          <>
            <span className={styles.detail}>
              {current ? 'Em turno' : range}
            </span>
            {note && !current && <span className={styles.note}>{note}</span>}
          </>
        )}
      </span>
    </button>
  )
}
