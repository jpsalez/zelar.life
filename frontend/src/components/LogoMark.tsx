import {
  LOGO_HEADS,
  LOGO_LIGHT,
  LOGO_LINES,
  LOGO_SIZE,
  LOGO_STROKE_WIDTH,
} from '../brand/logo.ts'

type LogoMarkProps = { className?: string }

export default function LogoMark({ className }: LogoMarkProps) {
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
      </g>
      <circle
        cx={LOGO_LIGHT.x}
        cy={LOGO_LIGHT.y}
        r={LOGO_LIGHT.r}
        fill="var(--peach)"
      />
    </svg>
  )
}
