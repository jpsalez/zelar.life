import { type ReactNode, useEffect, useRef } from 'react'
import styles from './Assistant.module.css'

// Substitui o cartão resolvido: leva o foco para cá e é anunciado.
export default function Outcome({ children }: { children: ReactNode }) {
  const paragraph = useRef<HTMLParagraphElement>(null)
  useEffect(() => paragraph.current?.focus(), [])

  return (
    <p ref={paragraph} className={styles.outcome} role="status" tabIndex={-1}>
      {children}
    </p>
  )
}
