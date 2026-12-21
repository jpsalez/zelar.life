import { X } from 'lucide-react'
import { type ReactNode, useEffect, useId, useRef } from 'react'
import styles from './Sheet.module.css'

type SheetProps = {
  open: boolean
  title: string
  onClose: () => void
  children: ReactNode
}

// Painel sobre <dialog>: sobe do rodapé no celular e vira diálogo centralizado
// a partir de 600px. Esc, toque fora e o botão fecham; o navegador devolve o
// foco a quem abriu. O botão de fechar vem por último no DOM para o foco
// inicial cair no primeiro campo.
export default function Sheet({ open, title, onClose, children }: SheetProps) {
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()

  useEffect(() => {
    const element = dialog.current
    if (!element) return
    if (open && !element.open) element.showModal()
    if (!open && element.open) element.close()
  }, [open])

  return (
    <dialog
      ref={dialog}
      className={styles.sheet}
      aria-labelledby={titleId}
      onClose={onClose}
      onClick={(event) => {
        if (event.target === event.currentTarget) event.currentTarget.close()
      }}
    >
      <div className={styles.handle} aria-hidden />
      <h2 id={titleId} className={styles.title}>
        {title}
      </h2>
      <div className={styles.body}>{children}</div>
      <button
        type="button"
        className={styles.close}
        aria-label="Fechar"
        onClick={() => dialog.current?.close()}
      >
        <X size={22} aria-hidden />
      </button>
    </dialog>
  )
}
