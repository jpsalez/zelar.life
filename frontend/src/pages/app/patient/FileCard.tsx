import { type ReactNode, useId } from 'react'
import styles from './FileCard.module.css'

type FileCardProps = {
  title: string
  action?: ReactNode // botão à direita do título
  children: ReactNode
}

// Cartão de um assunto, com o título e a ação na mesma linha.
export default function FileCard({ title, action, children }: FileCardProps) {
  const titleId = useId()

  return (
    <section className={`card ${styles.card}`} aria-labelledby={titleId}>
      <div className={styles.head}>
        <h2 id={titleId}>{title}</h2>
        {action}
      </div>
      {children}
    </section>
  )
}
