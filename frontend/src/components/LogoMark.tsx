import {
  LOGO_BALLOON,
  LOGO_HEADS,
  LOGO_LINES,
  LOGO_SIZE,
  LOGO_STROKE_WIDTH,
} from '../brand/logo.ts'

// `mono` desenha tudo numa cor só, sem o azul e o brilho do balão.
type LogoMarkProps = { className?: string; mono?: boolean }

export default function LogoMark({ className, mono = false }: LogoMarkProps) {
  const balloonColor = mono ? 'currentColor' : 'var(--blue)'
  const { x, y, rx, ry, angle } = LOGO_BALLOON.shine

  return (
    <svg
      viewBox={`0 0 ${LOGO_SIZE} ${LOGO_SIZE}`}
      aria-hidden
      className={className}
    >
      <g
        fill="none"
        stroke="currentColor"
        strokeWidth={LOGO_STROKE_WIDTH}
        strokeLinecap="round"
        strokeLinejoin="round"
      >
        {LOGO_LINES.map((d) => (
          <path key={d} d={d} />
        ))}
        {LOGO_HEADS.map((head) => (
          <circle key={head.x} cx={head.x} cy={head.y} r={head.r} />
        ))}
        <path d={LOGO_BALLOON.string} strokeWidth={LOGO_STROKE_WIDTH / 2} />
      </g>
      <path d={LOGO_BALLOON.knot} fill={balloonColor} />
      <path d={LOGO_BALLOON.heart} fill={balloonColor} />
      {!mono && (
        <ellipse
          cx={x}
          cy={y}
          rx={rx}
          ry={ry}
          transform={`rotate(${angle} ${x} ${y})`}
          fill="#fff"
          opacity={0.55}
        />
      )}
    </svg>
  )
}
