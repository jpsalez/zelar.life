import type { ReactNode } from 'react'
import styles from './Dock.module.css'

// Faixa sem altura, colada ao rodapé da coluna: o que está dentro (botão
// flutuante, aviso de desfazer) flutua sobre a lista sem empurrar nada.
export default function Dock({ children }: { children: ReactNode }) {
  return <div className={styles.dock}>{children}</div>
}
