import { encode } from 'uqr'
import styles from './Security.module.css'

const QUIET_ZONE = 4 // margem clara que o leitor exige, em módulos

// O QR desenhado como um caminho só: escuro sobre claro, qualquer que seja o
// fundo da tela.
export default function QrCode({
  text,
  label,
}: {
  text: string
  label: string
}) {
  const { data, size } = encode(text, { border: QUIET_ZONE })
  const path = data
    .flatMap((row, y) =>
      row.map((dark, x) => (dark ? `M${x} ${y}h1v1h-1z` : '')),
    )
    .join('')

  return (
    <svg
      className={styles.qr}
      viewBox={`0 0 ${size} ${size}`}
      role="img"
      aria-label={label}
      shapeRendering="crispEdges"
    >
      <path d={path} />
    </svg>
  )
}
