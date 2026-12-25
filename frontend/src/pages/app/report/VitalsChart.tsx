import type { ReportChart } from '../../../api/reports.ts'
import { formatInstant } from '../../../utils/date.ts'
import { formatWhen } from './labels.ts'
import styles from './Report.module.css'

const WIDTH = 320
const HEIGHT = 120
const PADDING = 16

const format = (value: number) => value.toLocaleString('pt-BR')

// Faixa normal ao fundo; fora dela o ponto é um losango com o valor.
export default function VitalsChart({ chart }: { chart: ReportChart }) {
  const { label, normal, points } = chart
  const values = [...points.map(({ value }) => value), ...(normal ?? [])]
  // Sem ponto ou sem número não há o que desenhar.
  if (points.length === 0 || !values.every(Number.isFinite)) return null
  const times = points.map(({ at }) => Date.parse(at))
  const low = Math.min(...values)
  const high = Math.max(...values)
  const first = Math.min(...times)
  const last = Math.max(...times)
  const scale = (value: number, from: number, to: number, size: number) =>
    from === to
      ? size / 2
      : PADDING + ((value - from) / (to - from)) * (size - 2 * PADDING)
  const x = (at: string) => scale(Date.parse(at), first, last, WIDTH)
  const y = (value: number) => HEIGHT - scale(value, low, high, HEIGHT)
  const caption = normal
    ? `${label} (faixa normal: ${format(normal[0])} a ${format(normal[1])})`
    : label

  const day = (time: number) =>
    formatInstant(new Date(time).toISOString(), {
      day: 'numeric',
      month: 'short',
    })

  return (
    <figure className={styles.chart}>
      <figcaption>{caption}</figcaption>
      <svg
        viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
        role="img"
        aria-label={`${caption}: ${points.map(({ value }) => format(value)).join(', ')}`}
      >
        {normal && (
          <rect
            className={styles.band}
            x={0}
            y={y(normal[1])}
            width={WIDTH}
            height={y(normal[0]) - y(normal[1])}
          />
        )}
        <polyline
          points={points.map(({ at, value }) => `${x(at)},${y(value)}`).join()}
        />
        {points.map((point, index) => {
          const [left, top] = [x(point.at), y(point.value)]
          return (
            <g key={index}>
              <title>{`${formatWhen(point.at)}: ${format(point.value)}`}</title>
              {point.outOfRange ? (
                <>
                  <path d={`M${left} ${top - 5}l5 5-5 5-5-5z`} />
                  <text x={left} y={top - 7}>
                    {format(point.value)}
                  </text>
                </>
              ) : (
                <circle cx={left} cy={top} r={3} />
              )}
            </g>
          )
        })}
      </svg>
      <div className={styles.axis}>
        <span>{day(first)}</span>
        <span>{day(last)}</span>
      </div>
    </figure>
  )
}
