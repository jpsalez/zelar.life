import {
  type CSSProperties,
  type MouseEvent,
  type PointerEvent,
  useRef,
  useState,
} from 'react'
import { flushSync } from 'react-dom'
import type { Gap, Schedule } from '../../../api/schedule.ts'
import { atClock, fromMinutes } from '../../../utils/date.ts'
import { DAY_MINUTES, daySegments, hoursLabel, sideBySide } from './dates.ts'
import ShiftBlock, { type BlockActions } from './ShiftBlock.tsx'
import styles from './TimeGrid.module.css'

export type OnSlot = (slot: Gap, anchor: HTMLElement) => void

type DayColumnProps = BlockActions & {
  day: string
  label: string
  now?: number // só em hoje, em minutos desde 00:00
  isPast: boolean
  schedule: Schedule
  draft?: Gap
  onSlot?: OnSlot
  onPast?: () => void // clicou num horário que já passou
}

type Range = { from: number; to: number }

const HOUR = 60
const STEP = 30 // o arraste anda de meia em meia hora
const DRAG_START = 15 // menos que isso ainda é um clique

const floorTo = (step: number, minute: number) =>
  Math.floor(minute / step) * step

const position = ({ from, to }: Range) =>
  ({ '--from': from, '--to': to }) as CSSProperties

const isOn = (selector: string, { target }: { target: EventTarget }) =>
  target instanceof Element && target.closest(selector) !== null

function minuteAt({ clientY, currentTarget }: MouseEvent<HTMLElement>) {
  const { top, height } = currentTarget.getBoundingClientRect()
  const minute = ((clientY - top) / height) * DAY_MINUTES
  return Math.min(Math.max(minute, 0), DAY_MINUTES - 1)
}

// Um dia da grade. Clicar num horário vago agenda ele todo; num espaço livre,
// uma hora; arrastar com o mouse marca outro período. O que o clique vai marcar
// aparece antes, sob o mouse. No toque, arrastar continua rolando a tela.
export default function DayColumn({
  day,
  label,
  now,
  isPast,
  schedule,
  draft,
  onSlot,
  onPast,
  ...actions
}: DayColumnProps) {
  const [drag, setDrag] = useState<Range | null>(null)
  const [hover, setHover] = useState<Range | null>(null)
  const dragOrigin = useRef<number | null>(null)
  const draftBlock = useRef<HTMLDivElement>(null)

  const segments = daySegments(day, schedule.shifts, schedule.gaps)
  const gaps = segments.filter(({ kind }) => kind === 'gap')
  const shifts = segments.filter(({ kind }) => kind === 'shift')
  const [draftSegment] = draft ? daySegments(day, [], [draft]) : []
  const pastUntil = isPast ? DAY_MINUTES : (now ?? 0)

  // O servidor recusa horário que já passou; o vago de agora começa nesta hora.
  function upcoming({ from, to }: Range): Range | null {
    if (to <= pastUntil) return null
    return { from: Math.max(from, floorTo(HOUR, pastUntil)), to }
  }

  const marked = drag ? upcoming(drag) : draftSegment

  function rangeAt(minute: number) {
    const hour = floorTo(HOUR, minute)
    const gap = gaps.find(({ from, to }) => from <= minute && minute < to)
    return upcoming(gap ?? { from: hour, to: hour + HOUR })
  }

  function startDrag(event: PointerEvent<HTMLElement>) {
    if (!onSlot || event.pointerType !== 'mouse' || event.button !== 0) return
    if (isOn('[data-shift]', event)) return
    event.currentTarget.setPointerCapture(event.pointerId)
    dragOrigin.current = minuteAt(event)
  }

  function move(event: PointerEvent<HTMLElement>) {
    if (!onSlot || event.pointerType !== 'mouse') return
    const minute = minuteAt(event)
    const origin = dragOrigin.current
    if (origin === null) {
      const next = isOn('[data-shift]', event) ? null : rangeAt(minute)
      if (next?.from !== hover?.from || next?.to !== hover?.to) setHover(next)
      return
    }
    if (!drag && Math.abs(minute - origin) < DRAG_START) return
    setHover(null)
    setDrag({
      from: floorTo(STEP, Math.min(origin, minute)),
      to: floorTo(STEP, Math.max(origin, minute)) + STEP,
    })
  }

  function pick(range: Range | null) {
    setDrag(null)
    setHover(null)
    if (!range) return onPast?.()
    // O bloco precisa estar na tela para o cartão abrir ao lado dele.
    flushSync(() => setDrag(range))
    if (draftBlock.current) {
      onSlot?.(
        {
          start: atClock(fromMinutes(range.from), day).toISOString(),
          end: atClock(fromMinutes(range.to), day).toISOString(),
        },
        draftBlock.current,
      )
    }
    setDrag(null)
  }

  return (
    <div
      className={styles.column}
      role="group"
      aria-label={label}
      data-pick={onSlot !== undefined}
      onPointerDown={startDrag}
      onPointerMove={move}
      onPointerLeave={() => setHover(null)}
      onPointerUp={() => {
        dragOrigin.current = null
      }}
      onPointerCancel={() => {
        dragOrigin.current = null
        setDrag(null)
      }}
      onClick={(event) => {
        // O turno e o vago são botões e respondem por si.
        if (!onSlot || isOn('button', event)) return
        pick(drag ? upcoming(drag) : rangeAt(minuteAt(event)))
      }}
    >
      {pastUntil > 0 && (
        <div
          className={styles.past}
          style={{ '--to': pastUntil } as CSSProperties}
          aria-hidden
        />
      )}
      {gaps.map((segment) => (
        <div
          key={segment.key}
          className={styles.slot}
          style={position(segment)}
        >
          <ShiftBlock
            segment={segment}
            layout="grid"
            {...actions}
            onGap={onSlot ? () => pick(upcoming(segment)) : actions.onGap}
          />
        </div>
      ))}
      {hover && (
        <div
          className={`${styles.slot} ${styles.hover}`}
          style={position(hover)}
          aria-hidden
        >
          <p>
            <strong>Agendar</strong>
            {hoursLabel(hover.from, hover.to)}
          </p>
        </div>
      )}
      {sideBySide(shifts).map(({ segment, lane, lanes }) => (
        <div
          key={segment.key}
          className={styles.slot}
          data-shift
          style={
            {
              ...position(segment),
              '--lane': lane,
              '--lanes': lanes,
            } as CSSProperties
          }
        >
          <ShiftBlock segment={segment} layout="grid" {...actions} />
        </div>
      ))}
      {marked && (
        <div
          // Outro período é outro bloco: o cartão reabre ao lado dele.
          key={`${marked.from}-${marked.to}`}
          ref={draftBlock}
          className={`${styles.slot} ${styles.draft}`}
          style={position(marked)}
        >
          <p>
            <strong>Novo turno</strong>
            {hoursLabel(marked.from, marked.to)}
          </p>
        </div>
      )}
      {now !== undefined && (
        <div
          className={styles.now}
          style={{ '--from': now } as CSSProperties}
          aria-hidden
        />
      )}
    </div>
  )
}
