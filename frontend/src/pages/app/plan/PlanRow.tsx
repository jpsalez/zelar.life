import { ChevronRight } from 'lucide-react'
import styles from './PlanRow.module.css'

type PlanRowProps = {
  title: string
  lines: string[]
  onOpen: () => void
}

// Uma linha da lista: nome, até duas linhas de apoio e a seta; a linha toda abre
// o detalhe.
export default function PlanRow({ title, lines, onOpen }: PlanRowProps) {
  return (
    <li>
      <button type="button" className={styles.row} onClick={onOpen}>
        <span className={styles.text}>
          <span className={styles.title}>{title}</span>
          {lines.map((line) => (
            <span key={line} className={styles.line}>
              {line}
            </span>
          ))}
        </span>
        <ChevronRight size={22} aria-hidden className={styles.chevron} />
      </button>
    </li>
  )
}
