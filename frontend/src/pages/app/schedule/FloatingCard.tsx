import { X } from 'lucide-react'
import { type ReactNode, useLayoutEffect, useId, useRef } from 'react'
import styles from './FloatingCard.module.css'

type FloatingCardProps = {
  open: boolean
  title: string
  anchor: HTMLElement | null
  onClose: () => void
  children: ReactNode
}

const MARGIN = 16
const GAP = 8

// Computador: cartão ao lado do bloco clicado. É um popover, então Esc e o
// toque fora fecham, e o foco volta ao bloco. O botão de fechar vem por último
// no DOM para o foco inicial cair na primeira ação.
export default function FloatingCard({
  open,
  title,
  anchor,
  onClose,
  children,
}: FloatingCardProps) {
  const card = useRef<HTMLDivElement>(null)
  const titleId = useId()

  useLayoutEffect(() => {
    const element = card.current
    if (!element) return
    if (!open) {
      if (element.matches(':popover-open')) element.hidePopover()
      return
    }
    if (!element.matches(':popover-open')) {
      element.showPopover()
      element.querySelector<HTMLElement>('input, button')?.focus()
    }
    if (!anchor) return

    const target = anchor.getBoundingClientRect()
    const { width, height } = element.getBoundingClientRect()
    const fitsRight = target.right + GAP + width <= innerWidth - MARGIN
    const before = target.left - GAP - width
    // Na visão Dia a coluna ocupa tudo: o cartão fica por cima, à direita.
    const inside = innerWidth - MARGIN - width
    const left = before >= MARGIN ? before : inside
    element.style.left = `${fitsRight ? target.right + GAP : left}px`
    element.style.top = `${Math.max(MARGIN, Math.min(target.top, innerHeight - height - MARGIN))}px`
  }, [open, anchor])

  return (
    <div
      ref={card}
      popover="auto"
      role="dialog"
      aria-labelledby={titleId}
      className={styles.card}
      // Tocar em outro bloco fecha este e abre o outro: só avisa se ficou fechado.
      onToggle={(event) => {
        if (
          event.newState === 'closed' &&
          !card.current?.matches(':popover-open')
        )
          onClose()
      }}
    >
      <h2 id={titleId} className={styles.title}>
        {title}
      </h2>
      {children}
      <button
        type="button"
        className={styles.close}
        aria-label="Fechar"
        onClick={() => card.current?.hidePopover()}
      >
        <X size={20} aria-hidden />
      </button>
    </div>
  )
}
