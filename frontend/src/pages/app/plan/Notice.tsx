import type { ReactNode } from 'react'
import styles from './Notice.module.css'

type NoticeProps = {
  title: string
  tone?: 'info' | 'warning'
  children: ReactNode
}

// Bloco cinza com um título e uma frase de apoio; âmbar quando é um aviso.
export default function Notice({
  title,
  tone = 'info',
  children,
}: NoticeProps) {
  return (
    <div
      className={styles.notice}
      data-tone={tone}
      role={tone === 'warning' ? 'status' : undefined}
    >
      <p className={styles.title}>{title}</p>
      <p className={styles.text}>{children}</p>
    </div>
  )
}
