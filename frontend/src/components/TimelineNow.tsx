import { useEffect, useRef } from 'react'
import styles from './Timeline.module.css'

// A marcação "Agora". Ao aparecer, leva a tela até ela: o que já passou fica
// acima e o que vem a seguir, à vista.
export default function TimelineNow() {
  const row = useRef<HTMLLIElement>(null)

  useEffect(() => {
    row.current?.scrollIntoView({ block: 'center' })
  }, [])

  return (
    <li ref={row} className={`${styles.row} ${styles.now}`}>
      <span className={styles.time}>Agora</span>
      <span className={styles.rail} />
      <span className={styles.nowLine} />
    </li>
  )
}
